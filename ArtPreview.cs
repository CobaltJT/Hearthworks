using Godot;
using Hearth;
using System;
using System.IO;
using System.Linq;
using V = Godot.Vector2;

public partial class Main
{
    bool artPreview, artCapturing;

    // Capture open and closed doors in the same paused lab without changing the camera.
    async void PrepareArtCapture(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            artCapturing = true;
            artPreview = false;
            paused = true;
            world = Scenarios.Build(world.Data, new Setup("lab", 231));
            foreach (var (x, y, id) in new[] {
                (13, 13, "tree"), (26, 13, "oak"), (13, 19, "bush"), (25, 21, "tree"), (17, 21, "rock")
            }) world.Objects.Add(new Cell(x, y), id);
            world.RebuildRooms();
            foreach (string command in new[] {
                "move player 21 18", "template luxury 14 14", "template garden 21 14",
                "place planter 20 15", "template bedroom 21 20 1",
                "resident Free", "move r0 18 19", "items r0 wood 3",
                "resident Free", "move r1 22 17",
                "visitor Verdant", "move v0 23 15"
            }) world.Command(command);
            world.Audit();
            if (DisplayServer.GetName() == "headless") throw new InvalidOperationException("Capture requires a graphical renderer.");
            await Capture("before");
            artPreview = true;
            Cell horizontalDoor = new(16, 18), verticalDoor = new(21, 22);
            await CapturePair("");
            SetDoor(horizontalDoor, new(16, 19), "Open");
            SetDoor(verticalDoor, new(20, 22), "Open");
            var wallCells = world.Objects.Where(o => o.Value == "wall").Select(o => o.Key).ToArray();
            // The art fixture swaps all walls at once. Use a temporary empty
            // pack for recovered planks without changing the displayed pack.
            var originalPack = LocalActor.Bag;
            LocalActor.Bag = new Inventory(160);
            try
            {
                foreach (var wall in wallCells)
                {
                    world.Command($"demolish {wall.X} {wall.Y}");
                    world.Command($"place brick {wall.X} {wall.Y}");
                }
            }
            finally { LocalActor.Bag = originalPack; }
            await CapturePair("stone-");
            GD.Print("Verified open and closed doors in both orientations, with wood and stone walls.");
            GetTree().Quit();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }

        async System.Threading.Tasks.Task CapturePair(string prefix)
        {
            Cell horizontalDoor = new(16, 18), verticalDoor = new(21, 22);
            CheckDoor(horizontalDoor, new(16, 19), new(16, 17));
            CheckDoor(verticalDoor, new(20, 22), new(22, 22));
            await Capture(prefix + "open");
            SetDoor(horizontalDoor, new(16, 19), "Close");
            SetDoor(verticalDoor, new(20, 22), "Close");
            world.Audit();
            await Capture(prefix + "closed");
        }

        void SetDoor(Cell door, Cell from, string action)
        {
            var playerPosition = LocalActor.Position;
            try
            {
                LocalActor.Position = from.Center;
                if (!world.Begin(LocalActor, door, action))
                    throw new InvalidOperationException($"Could not {action} door at {door}.");
            }
            finally { LocalActor.Position = playerPosition; }
        }

        void CheckDoor(Cell door, Cell from, Cell to)
        {
            var jamb = new Cell(door.X + (from.X == to.X ? 1 : 0), door.Y + (from.Y == to.Y ? 1 : 0));
            if (!world.Open(from) || !world.Open(door) || !world.Open(to) || !StructureAt(jamb) ||
                world.Open(jamb) || DoorRotated(door) != (from.Y == to.Y))
                throw new InvalidOperationException($"Unexpected passage geometry at {door}.");
            var probe = new Actor(from.Center);
            var towardDoor = (door.Center - from.Center) / 8;
            SetDoor(door, from, "Close");
            for (int i = 0; i < 16; i++) world.Move(probe, towardDoor);
            if (world.Open(door) || Cell.At(probe.Position) != from)
                throw new InvalidOperationException($"Closed door at {door} did not block travel.");
            SetDoor(door, from, "Open");
            probe.Position = from.Center;
            for (int i = 0; i < 16; i++) world.Move(probe, towardDoor);
            if (!world.Open(door) || Cell.At(probe.Position) != to)
                throw new InvalidOperationException($"Open door at {door} did not allow travel.");
        }

        async System.Threading.Tasks.Task Capture(string name)
        {
            QueueRedraw();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var frame = GetViewport().GetTexture().GetImage();
            var err = frame.SavePng(Path.Combine(directory, name + ".png"));
            if (err != Error.Ok) throw new IOException("Screenshot failed: " + err);
        }
    }

    void ArtRect(V p, float x, float y, float w, float h, string hex) =>
        DrawRect(new(p + new V(x, y), new V(w, h)), Ink(hex));

    void ArtPoly(V p, string hex, params float[] xy)
    {
        var points = new V[xy.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = p + new V(xy[i * 2], xy[i * 2 + 1]);
        DrawColoredPolygon(points, Ink(hex));
    }

    void ArtStroke(V p, float ax, float ay, float bx, float by, string hex, float width = 1) =>
        DrawLine(p + new V(ax, ay), p + new V(bx, by), Ink(hex), width, true);

    void ArtDot(V p, float x, float y, float radius, string hex) =>
        DrawCircle(p + new V(x, y), radius, Ink(hex), true, -1, true);

    void ArtShadow(V p, float w, float y = 12) =>
        ArtPoly(p, "29352d30", -w, y, -w * .7f, y - 5, w * .6f, y - 5,
            w + 4, y, w * .72f, y + 6, -w * .6f, y + 6);

    static readonly string[] MeadowInks = { "8e9f71", "90a173", "91a174", "8f9f71", "92a375" };
    static int TextureSeed(Cell c) => (c.X * 97 + c.Y * 233 + c.X * c.Y * 31) & 4095;
    void PreviewGround(Cell c, V p, bool garden)
    {
        string ground = world.Ground(c);
        int h = TextureSeed(c);
        if (world.Floors.Contains(c))
        {
            ArtRect(p, -22, -22, 44, 44, "805740");
            for (int j = 0; j < 4; j++)
            {
                float y = -22 + j * 11;
                ArtRect(p, -22, y, 44, 10, ((h + j) & 2) == 0 ? "bd8c61" : "c29368");
                ArtRect(p, -22, y + 1, 44, 1, "d2a777");
                int seam = ((c.Y * 4 + j) * 13 + c.X * 14) % 35 - 17;
                ArtRect(p, seam, y + 1, 1, 9, "94684e");
                ArtRect(p, -19 + ((h >> 2) + j * 9) % 22, y + 6, 8, 1, "a978542f");
            }
            return;
        }

        ArtRect(p, -22, -22, 44, 44, garden ? "9eaa79" : ground switch
        { "water" => "587e82", "forest" => "768b60", "soil" => "ac956e", "rocky" => "9d9f90", _ => MeadowInks[h % MeadowInks.Length] });
        if (ground == "water")
        {
            ArtRect(p, h % 13 - 16, h % 17 - 8, 16, 1, "95b6ab77");
            return;
        }

        for (int i = 0; i < 3; i++)
        {
            int k = h ^ (i * 961 + 53);
            int x = k % 34 - 17;
            int y = k / 23 % 34 - 17;
            ArtStroke(p, x - 3, y - 4, x, y, "6578505b");
            ArtStroke(p, x, y, x + 3, y - 5, "b6bd875b");
        }
        if (garden && h % 3 == 0)
        {
            int x = h % 12 - 6, y = h / 21 % 17 - 8;
            ArtDot(p, x, y, 1.8f, "eee0a1"); ArtDot(p, x + 4, y - 3, 1.2f, "f3e8b3");
        }
    }

    bool StructureAt(Cell c) => world.At(c) is "wall" or "brick" or "door";

    bool DoorRotated(Cell cell)
    {
        int across = (StructureAt(new(cell.X - 1, cell.Y)) ? 1 : 0) +
            (StructureAt(new(cell.X + 1, cell.Y)) ? 1 : 0);
        int along = (StructureAt(new(cell.X, cell.Y - 1)) ? 1 : 0) +
            (StructureAt(new(cell.X, cell.Y + 1)) ? 1 : 0);
        return along > across;
    }

    void DrawPreviewDoor(V p, Cell cell)
    {
        bool rotated = DoorRotated(cell);
        const float h = Tile / 2;
        void R(float x, float y, float w, float depth, string hex)
        {
            if (rotated) ArtRect(p, -y - depth, x, depth, w, hex);
            else ArtRect(p, x, y, w, depth, hex);
        }
        V Rotate(float x, float y) => rotated ? new V(-y, x) : new V(x, y);

        if (world.Closed.Contains(cell))
        {
            // The closed leaf covers the entire blocked opening, with no separate slab.
            R(-h, -h, Tile, Tile, "473129");
            R(-h + 3, -h + 2, Tile - 6, Tile - 4, "955f41");
            for (int i = 0; i < 5; i++)
            {
                float x = -17 + i * 7;
                R(x, -19, 6, 37, i % 2 == 0 ? "ab704a" : "9c6443");
                R(x + 5, -17, 1, 34, "805137");
            }
            R(-19, -20, 38, 4, "c4986a");
            R(-18, -12, 36, 4, "523c32");
            R(-18, 8, 36, 4, "523c32");
            R(-17, -12, 34, 1, "7b6555");
            R(-17, 8, 34, 1, "7b6555");
            R(8,-5,6,9,"623d2c");
            var latch = Rotate(11, -1);
            ArtDot(p, latch.X, latch.Y, 2.4f, "e6b96f");
        }

        // Open: only the two jambs, leaving the underlying surface uninterrupted.
        R(-h, -11, 4, 22, "4c3b32");
        R(h - 4, -11, 4, 22, "4c3b32");
        R(-h, -11, 3, 5, "d2ab82");
        R(h - 3, -11, 3, 5, "d2ab82");
    }

    void DrawWallBlock(V p, Cell cell, bool stone)
    {
        const float h = Tile / 2;
        int grain = TextureSeed(cell);
        string edge = stone ? "414743" : "4b3730";
        string top = stone ? "858a83" : "8d6a53";
        string light = stone ? "a7aaa0" : "b69371";
        string face = stone ? "656b64" : "6e4b3b";
        string mark = stone ? "747b74" : "795743";

        // The entire tile is one wall block, including its shaded faces.
        ArtRect(p, -h, -h, Tile, Tile, edge);
        ArtRect(p, -h + 1, -h + 1, Tile - 2, 29, top);
        ArtRect(p, -h + 1, 8, Tile - 2, 13, face);
        ArtRect(p, -h + 1, -h + 1, Tile - 2, 2, light);
        ArtRect(p, -h + 1, -h + 3, 2, 26, light);
        ArtRect(p, -h + 3, 7, Tile - 5, 1, light);
        ArtRect(p, -h + 3, 19, Tile - 5, 1, mark);
        for (int i = 0; i < 3; i++)
        {
            int k = (grain + i * 31) % 121;
            float x = -h + 6 + k % 16;
            float y = -h + 7 + i * 6 + k % 3;
            ArtRect(p, x, y, 7 + k % 8, 1, mark);
        }
    }

    // Draw the two-cell furniture as one object. Rotate the geometry rather
    // than repeating sprites or leaving a visually empty blocked tile.
    void DrawSizedFurniture(V anchor, string id, Cell size, int rotation)
    {
        V center = anchor + new V((size.X - 1) * Tile / 2, (size.Y - 1) * Tile / 2);
        DrawSetTransform(center, rotation * Mathf.Pi / 2, V.One);
        void R(float x, float y, float w, float h, string col) => ArtRect(V.Zero, x, y, w, h, col);
        void L(float ax, float ay, float bx, float by, string col, float w = 1) => ArtStroke(V.Zero, ax, ay, bx, by, col, w);
        if (id == "bed")
        {
            // 1 × 2 base: timber frame fills the reserved footprint.
            R(-21, -43, 42, 86, "543a34");
            R(-18, -40, 36, 80, "9e6d4e");
            R(-17, -35, 34, 69, "c1aa84");
            R(-15, -33, 30, 19, "eee1bc");
            R(-11, -30, 22, 12, "fff2d6");
            R(-16, -12, 32, 47, "3f6662");
            R(-16, -12, 32, 6, "8eb19a");
            R(-14, 24, 28, 4, "769882");
            L(-13, 30, 13, 30, "b6bf9a");
            R(-21, -43, 42, 7, "87563f"); R(-19, -42, 38, 2, "c4986a");
            R(-21, 35, 42, 8, "87563f"); R(-19, 35, 38, 2, "d2a06c");
        }
        else
        {
            // 2 × 1 base: broad bench top with braces and recognizable tools.
            R(-43, -21, 86, 42, "523929");
            R(-39, -18, 78, 35, "80543b");
            R(-39, 3, 5, 16, "523929"); R(34, 3, 5, 16, "523929");
            R(-43, -20, 86, 25, "bd8c61");
            for (int y = -17; y < 5; y += 7) L(-41, y, 41, y, "956846");
            R(-43, 4, 86, 5, "e0b27a"); R(-42, 9, 84, 5, "80543b");
            R(-33, -16, 23, 12, "9b704b"); R(-31, -14, 19, 8, "d8b381");
            R(-4, -15, 5, 19, "684834"); R(-10, -17, 17, 6, "596266");
            R(13, -11, 23, 8, "d5bc8d"); R(31, -10, 5, 6, "615243");
            L(11, -14, 29, -14, "755135");
            R(-41, 12, 7, 8, "65452f"); R(34, 12, 7, 8, "65452f");
        }
        DrawSetTransform(V.Zero, 0, V.One);
    }

    bool PreviewObject(V p, string id, Cell cell)
    {
        void R(float x,float y,float w,float h,string col) => ArtRect(p,x,y,w,h,col);
        void P(string col, params float[] xy) => ArtPoly(p,col,xy);
        void D(float x,float y,float r,string col) => ArtDot(p,x,y,r,col);
        void L(float ax,float ay,float bx,float by,string col,float w=1) => ArtStroke(p,ax,ay,bx,by,col,w);
        switch (id)
        {
            case "wall":
            case "brick":
                DrawWallBlock(p, cell, id == "brick");
                return true;
            case "door":
                DrawPreviewDoor(p, cell);
                return true;
            case "bed":
                ArtShadow(p, 14, 17);
                P("543a34", -15,-22, 15,-22, 16,20, -16,20); R(-12,-19,24,34,"a57456");
                R(-11,-17,22,10,"e8d8ae"); R(-8,-16,16,6,"fff2d6");
                R(-11,-7,22,21,"3f6662"); R(-11,-7,22,3,"8eb19a"); R(-9,9,18,3,"769882");
                L(-9,13,9,13,"b6bf9a"); R(-15,15,30,4,"87563f"); R(-14,18,3,4,"543a34"); R(11,18,3,4,"543a34"); return true;
            case "rug":
                R(-19,-18,38,35,"673e47"); R(-17,-16,34,31,"9d5a50"); R(-14,-13,28,25,"b77359");
                P("e0b283", 0,-10, 9,0, 0,10, -9,0);
                P("74494b", 0,-6, 5,0, 0,6, -5,0);
                for (int i=-16;i<=17;i+=4){L(i,-17,i,-20,"dcbb86");L(i,16,i,19,"dcbb86");} return true;
            case "chair": case "seat":
                ArtShadow(p, 12, 14);
                R(-11,-6,3,22,"583f35"); R(8,-6,3,22,"583f35"); R(-13,-14,26,10,"684838");
                R(-12,-14,24,3,"cc9c6e"); P("af7851", -10,-5, 10,-5, 12,9, -12,9);
                L(-10,1,10,1,"d9a679"); R(-12,9,24,4,"80543b"); return true;
            case "counter":
                ArtShadow(p, 20, 14);
                R(-21,-10,42,29,"5b3e31"); R(-18,-6,36,22,"94633f");
                R(-15,-4,12,17,"805134"); R(3,-4,12,17,"805134");
                R(-21,-17,42,23,"ba8853"); R(-21,3,42,4,"e1b680");
                L(-17,-10,17,-10,"d1a26d"); L(-17,-2,17,-2,"cf9b65");
                return true;
            case "barrel":
                ArtShadow(p, 17, 15);
                P("674832",-13,-17,13,-17,18,0,13,19,-13,19,-18,0);
                P("a97647",-10,-15,11,-15,15,0,11,16,-11,16,-15,0);
                L(-6,-13,-8,0,"c69155"); L(-8,0,-6,16,"c69155");
                L(6,-13,8,0,"755133"); L(8,0,6,16,"755133");
                R(-16,-4,32,4,"62666a"); R(-14,11,28,4,"62666a");
                D(0,-15,12,"573e31"); D(0,-15,10,"b88456"); L(-8,-15,8,-15,"815b3a");
                D(4,-16,2,"66492e"); return true;
            case "ornate": case "cabinet": case "chest":
                ArtShadow(p, 17);
                P("5a413a", -17,-14, 16,-14, 17,16, -17,16); R(-15,-12,30,25,"966342");
                P("ca9560", -17,-14, -12,-19, 13,-19, 17,-14, 14,-9, -14,-9);
                R(-15,-7,30,3,"664738"); R(-12,1,24,1,"b48356"); R(-15,12,30,3,"79513b");
                R(-4,-7,8,7,"d2a865"); R(-1,-5,2,3,"614736"); return true;
            case "lamp":
                ArtShadow(p,8);
                D(0,-8,17,"f4c57835"); R(-2,-11,4,26,"79583d"); R(-7,12,14,4,"563e33");
                P("724d3a", -8,-15, 8,-15, 11,-4, -11,-4); R(-5,-13,10,7,"ffe7a4");
                D(0,-10,3,"fff5cb"); R(-9,-16,18,2,"c09061"); return true;
            case "oak": case "tree":
                ArtShadow(p,id == "oak" ? 27 : 21,17);
                P("624b3b", -8,12, -6,-12, 5,-15, 6,11, 11,17, -10,17);
                L(-3,12,-2,-9,"9b7955",2);
                P("3b5946",-22,-12,-25,-23,-15,-40,-4,-43,10,-39,23,-25,25,-10,12,4,-6,3);
                P("56734f",-22,-17,-20,-31,-10,-39,1,-37,6,-27,1,-15,-10,-9);
                P("6c8958",-15,-29,-10,-39,-3,-41,8,-35,12,-26,4,-19,-7,-20);
                P("486649",3,-23,14,-30,22,-24,24,-14,17,-4,8,-3,3,-10);
                P("819962",-15,-31,-9,-37,-3,-35,2,-30,-7,-28);
                D(11,-15,2,"8b9b66"); D(-14,-20,1.5f,"adad72"); return true;
            case "planter": case "hedge": case "bush":
                ArtShadow(p,16,10);
                if (id=="planter") { P("7c553f",-17,0,16,0,13,15,-14,15); R(-18,0,36,4,"c38b65"); }
                P("495f48",-17,2,-17,-6,-12,-12,-6,-10,1,-17,11,-14,17,-9,17,3,9,8,-8,7);
                P("759052",-14,-5,-11,-10,-5,-9,-3,-4,-8,0);
                P("98a261",-3,-8,1,-15,8,-13,13,-8,6,-5); P("628052",5,-5,13,-9,17,-6,16,0,9,4);
                string flower = id=="bush" ? "b65d58" : "f2d89a";
                D(-8,-5,3,flower); D(3,-11,2.4f,flower); D(10,-6,2.7f,flower); D(4,1,1.7f,flower); return true;
            case "rock":
                ArtShadow(p,15,10);
                P("565951",-15,6,-17,-3,-8,-12,6,-13,14,-6,16,6,6,10,-10,10);
                P("9a9d8e",-16,-3,-8,-12,6,-13,13,-6,5,-3,-1,3,-10,3);
                L(-8,-10,5,-11,"c6c7ad"); return true;
            default: return false;
        }
    }

    void PreviewPerson(V p, Actor actor, int role)
    {
        bool seated = actor is Worker { VisitSeat: not null } or Worker { LeisureSeat: not null };
        if (seated) p += new V(0, 5);
        string coat = role switch { 0 => "527c73", 1 => "865b86", _ => "c08b4d" };
        string trim = role switch { 0 => "9bb7a0", 1 => "d8aecf", _ => "efd191" };
        void P(string col,params float[] xy) => ArtPoly(p,col,xy);
        void R(float x,float y,float w,float h,string col) => ArtRect(p,x,y,w,h,col);
        void D(float x,float y,float r,string col) => ArtDot(p,x,y,r,col);
        ArtShadow(p, 12, 14);
        if (seated) P("302f39",-8,6,8,6,13,12,4,12,0,10,-4,12,-13,12);
        else P("302f39",-8,6,8,6,10,17,3,17,0,12,-3,17,-10,17);
        P("403a3a",-12,11,-11,-7,-6,-12,6,-12,11,-7,12,11,3,13,-3,13);
        P(coat,-10,9,-9,-7,-4,-11,5,-11,9,-6,10,9,3,11,-4,11);
        P(trim,-8,-7,0,-13,8,-8,3,-3,-3,-3);
        R(-8,5,16,2,"423c40");
        D(0,-14,7.3f,"423739"); D(0,-13,5.5f,"d5a680"); D(-1,-14,4.2f,"f0c797");
        if (role == 1)
        {
            P("533c59",-9,-16,-7,-23,0,-27,8,-21,10,-15,4,-17,-2,-19);
            P("a877a3",-7,-21,0,-25,6,-21,8,-18,0,-20);
            P("f2deb0", 0,-39,5,-34,0,-29,-5,-34);
        }
        else if (role == 2)
        {
            P("664937",-9,-14,-8,-21,-1,-24,7,-21,9,-15,2,-17,-4,-15);
            P("e4b575",-8,-19,-1,-24,6,-21,9,-18,2,-19);
        }
        else
        {
            P("533d35",-7,-15,-7,-21,-2,-24,5,-22,7,-17,3,-19,-3,-17);
            P("815849",-6,-20,-2,-23,4,-21,0,-19);
        }
        if (actor is Worker w && w.Bag["wood"] > 0)
        {
            R(6,-2,13,9,"594232"); R(7,-2,12,2,"a9754d");
            R(8,1,12,2,"bd885b"); R(7,4,12,2,"a9754d");
            R(11,-3,2,10,"e0c495"); D(19,2,2,"d3a877");
        }
    }
}
