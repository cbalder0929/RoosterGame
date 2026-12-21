using System.Collections.Generic;
using RoosterGame.World;

namespace LevelGen
{
    // Level 2 - "El Camino Largo": the long road to the palenque (~2 minutes).
    // Coordinates are world pixels, tiles are 64 px, the ground line is y = 592 and every (x, y) is a TOP-LEFT
    // corner, except checkpoints (centre x, feet y) and flowers (centre). Jump: ~169 px high, ~295 px far.
    //
    //   A  El Pueblo        0 -  2560   warm-up: crate, first gap, nopal, spikes
    //   B  Los Magueyes  2560 -  5760   first ferry platform, spike bed + plank, a hill and a pit
    //   C  La Subida     5760 -  9600   lift up to the mesa, steps down, the pillar forest
    //   D  Las Barrancas 9600 - 13056   ravine (ferry -> island -> lift -> island), gauntlet, twin ferries
    //   E  El Mercado   13056 - 17600   two-tier market (high road / low road), the plaza
    //   F  La Recta     17600 - 20736   final ravine, last gauntlet, twin ferries again
    //   G  El Palenque  20736 - 23040   the approach, the gate and the arena
    public static class Level2Layout
    {
        public const int T = 64, GY = 592, VH = 720;
        public const int ArenaX = 21760, ArenaW = 1280, Width = ArenaX + ArenaW;

        private static LevelData _d;

        private static void G(int x0, int x1, int top = GY, string style = "grass") =>
            _d.Ground.Add(new GroundData { X = x0, Width = x1 - x0, Top = top, Style = style });

        private static void P(string type, int x, int y) => _d.Platforms.Add(new PlacedData { Type = type, X = x, Y = y });

        /// <summary>Obstacle standing on a surface whose top is <paramref name="top"/>.</summary>
        private static void O(string type, int x, int top = GY) =>
            _d.Obstacles.Add(new PlacedData { Type = type, X = x, Y = top - EnvironmentCatalog.Get(type).Height });

        private static void Spikes(int x, int count, int top = GY)
        {
            for (int i = 0; i < count; i++) O("spikes_maguey", x + i * T, top);
        }

        private static void D(string type, int x, int top = GY, string layer = "back") =>
            _d.Decor.Add(new PlacedData { Type = type, X = x, Y = top - EnvironmentCatalog.Get(type).Height, Layer = layer });

        private static void DAt(string type, int x, int y) => _d.Decor.Add(new PlacedData { Type = type, X = x, Y = y });

        private static void M(string type, int x, int y, int toX, int toY, float period, float phase = 0f) =>
            _d.MovingPlatforms.Add(new MovingPlatformData { Type = type, X = x, Y = y, ToX = toX, ToY = toY, Period = period, Phase = phase });

        /// <summary>Checkpoint at centre x on a surface, marked by a lamp post that lights up.</summary>
        private static void CP(int x, int top = GY)
        {
            _d.Checkpoints.Add(new PointData { X = x, Y = top });
            D("lamp_post", x - 24, top);
        }

        private static void F(int x, int y) => _d.Collectibles.Add(new PointData { X = x, Y = y });

        public static LevelData Build()
        {
            _d = new LevelData
            {
                Name = "Level 2 - El Camino Largo",
                Width = Width, Height = VH, TileSize = T, GroundY = GY,
                Spawn = new PointData { X = 96, Y = GY },
                KillY = VH + 160,
                Tutorial = false,
                Parallax =
                {
                    new LayerData { Textures = { "bg_far" }, Factor = 0.10f, Y = 0 },
                    new LayerData { Textures = { "bg_near_1" }, LeadingGap = 1280, Factor = 0.55f, Y = 0 },
                },
                Foreground = new LayerData { Textures = { "fg_overlay" }, Factor = 1.20f, Y = GY },
                Arena = new ArenaData { X = ArenaX, Width = ArenaW, TriggerX = ArenaX + 96 },
            };

            // ------------------------------------------------------------ A. El Pueblo (warm-up)
            G(0, 1536);
            D("lamp_post", 136); D("lamp_post", 664); DAt("papel_picado", 160, 402);
            D("talavera_pot", 232); D("talavera_pot", 330); D("olla", 470); D("grass_tuft", 560);
            D("agave_plant", 880); D("grass_tuft", 1260); D("grass_tuft", 1380);
            O("crate", 768); F(800, 470);                       // hop onto the crate
            P("platform_stone_3", 1024, 464); F(1120, 380);     // first raised platform
            F(1350, 540);
            // gap 1536 - 1728
            F(1632, 470);                                       // grab it mid-jump
            G(1728, 2560);
            D("olla", 1780); D("grass_tuft", 2100); D("agave_plant", 2380);
            O("nopal", 1984); F(2016, 380);                     // jump the cactus high
            Spikes(2240, 2);
            CP(2464);

            // ------------------------------------------------------------ B. Los Magueyes
            // pit 2560 - 3328: first ferry
            M("platform_wood_3", 2592, 528, 3104, 528, 5f);
            F(2944, 370);
            G(3328, 4224);
            D("grass_tuft", 3360); D("grass_tuft", 3420); D("talavera_pot", 3800); D("lamp_post", 4140);
            Spikes(3520, 4);
            P("platform_wood_3", 3552, 448); F(3648, 400);      // plank over the spike bed
            O("crate", 3904); O("pillar", 3968); F(4000, 410);  // crate -> pillar steps
            G(4224, 4416, GY - 64); G(4416, 4608, GY - 128); G(4608, 4800, GY - 64);   // a little hill
            D("agave_plant", 4448, GY - 128); F(4512, 330);
            // pit 4800 - 5120 with a one-way plank to help
            P("platform_wood_2", 4896, 480);
            G(5120, 5760);
            D("agave_plant", 5160); D("olla", 5620); D("grass_tuft", 5420);
            O("nopal", 5312); O("nopal", 5504); F(5440, 540);   // land between the two cacti
            CP(5664);

            // ------------------------------------------------------------ C. La Subida
            G(5760, 5952, GY - 64); G(5952, 6144, GY - 128);
            D("talavera_pot", 5990, GY - 128);
            // shaft 6144 - 6464: ride the lift up to the mesa
            M("platform_wood_3", 6176, 488, 6176, 240, 4.5f);   // bottoms out a little below the ledge: step down onto it
            G(6464, 7232, 272);                                 // the mesa (only the lift gets you up here)
            D("agave_plant", 6500, 272); D("grass_tuft", 7090, 272);
            Spikes(6720, 2, 272); F(6752, 200);
            O("crate", 6976, 272); F(7008, 190);
            G(7232, 7424, 336); G(7424, 7616, 464);              // steps back down
            F(7328, 280);
            G(7616, 9600);
            D("grass_tuft", 7650); D("talavera_pot", 7740);
            // pillar forest
            O("pillar", 7872); Spikes(7936, 4); F(8064, 270);
            O("pillar", 8192); Spikes(8256, 3); F(8352, 270);
            O("pillar", 8448);
            P("platform_talavera_4", 8640, 400); F(8768, 340);
            D("agave_plant", 8960); D("grass_tuft", 9180); D("talavera_pot", 9420);
            O("nopal", 9088);
            O("crate", 9280); O("crate", 9344); O("crate", 9344, GY - 64);
            CP(9504);

            // ------------------------------------------------------------ D. Las Barrancas
            // ravine 9600 - 10688: ferry -> stone island -> lift -> stone island -> drop
            M("platform_wood_2", 9632, 528, 9888, 528, 4f);
            P("platform_stone_3", 10048, 464);
            M("platform_wood_2", 10304, 560, 10304, 368, 4f);
            F(10368, 230);
            P("platform_stone_2", 10496, 368);
            G(10688, 12160);
            CP(10784);
            D("grass_tuft", 10840); D("grass_tuft", 11240); D("olla", 11300); D("agave_plant", 11680);
            Spikes(10944, 4);
            P("platform_wood_3", 10976, 448); F(11072, 390);
            O("crate", 11392); O("crate", 11456); O("crate", 11456, GY - 64); F(11488, 400);
            Spikes(11520, 2);
            O("nopal", 11840);
            D("talavera_pot", 12000);
            // pit 12160 - 13056: twin ferries, they meet in the middle
            M("platform_wood_2", 12192, 528, 12480, 528, 4f);
            M("platform_wood_2", 12608, 464, 12896, 464, 4f, 0.5f);
            F(12608, 340);

            // ------------------------------------------------------------ E. El Mercado
            G(13056, 15360);
            CP(13184);
            // low road
            Spikes(13376, 3);
            O("nopal", 13760);
            Spikes(14016, 3);
            O("crate", 14400); O("pillar", 14464);
            Spikes(14592, 2);
            O("nopal", 14912); F(14944, 380);
            Spikes(15104, 2);
            D("olla", 13650); D("talavera_pot", 13900); D("olla", 14260); D("talavera_pot", 14800); D("olla", 15000);
            // high road (cempasuchil up here)
            P("platform_wood_2", 13184, 480);
            P("platform_talavera_3", 13376, 400); F(13472, 340);
            P("platform_wood_3", 13664, 416);
            P("platform_talavera_4", 13952, 400); F(14080, 340);
            P("platform_wood_3", 14592, 448);
            // pit 15360 - 15680 with a plank
            P("platform_wood_2", 15456, 496);
            // the plaza (raised)
            G(15680, 15872); G(15872, 16064, GY - 64); G(16064, 16832, GY - 128); G(16832, 17024, GY - 64); G(17024, 17600);
            D("lamp_post", 16100, GY - 128); D("lamp_post", 16628, GY - 128); DAt("papel_picado", 16124, GY - 128 - 190); D("talavera_pot", 16180, GY - 128); D("olla", 16720, GY - 128);
            O("nopal", 16320, GY - 128); F(16352, 250);
            Spikes(16576, 2, GY - 128); F(16640, 330);
            D("grass_tuft", 17100);
            CP(17408);

            // ------------------------------------------------------------ F. La Recta Final
            // ravine 17600 - 18624: long ferry -> island -> jump down
            M("platform_wood_3", 17632, 528, 17984, 528, 5f);
            P("platform_stone_2", 18240, 464); F(18304, 400);
            G(18624, 19840);
            D("agave_plant", 18660); D("grass_tuft", 18990); D("grass_tuft", 19160);
            Spikes(18816, 2);
            O("nopal", 19072);
            Spikes(19264, 3);
            P("platform_wood_3", 19264, 464); F(19360, 400);
            O("crate", 19584); O("pillar", 19648);
            CP(19776);
            // pit 19840 - 20736: twin ferries again, faster
            M("platform_wood_2", 19872, 528, 20160, 528, 3.5f);
            M("platform_wood_2", 20288, 464, 20576, 464, 3.5f, 0.5f);
            F(20288, 330);

            // ------------------------------------------------------------ G. El Palenque
            G(20736, ArenaX);
            CP(20864);
            D("lamp_post", 20900); D("lamp_post", 21428); DAt("papel_picado", 20924, 402);
            D("talavera_pot", 20990); D("agave_plant", 21140); D("olla", 21300); D("grass_tuft", 21560);
            F(21100, 540); F(21250, 540);
            D("arena_gate", ArenaX - 256);
            G(ArenaX, Width, style: "arena");

            return _d;
        }
    }
}
