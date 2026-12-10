using System.Collections.Generic;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>One task in a studio area: what is built and how many stars it costs.</summary>
    public sealed class StudioTask
    {
        public readonly string Name;
        public readonly int Cost;
        /// <summary>What it builds: an art id under Resources/Areas (its card picture; its layer is area_&lt;key&gt;_layer_…), or null.</summary>
        public readonly string Art;
        /// <summary>Where it stands: the centre of its layer in the area painting's pixels (y from the top).</summary>
        public readonly Vector2 At;
        public StudioTask(string name, int cost, string art = null, float x = 0f, float y = 0f)
        {
            Name = name;
            Cost = cost;
            Art = art;
            At = new Vector2(x, y);
        }
    }

    /// <summary>A part of the studio lot the player renovates, task by task.</summary>
    public sealed class StudioArea
    {
        public readonly string Name;
        public readonly IReadOnlyList<StudioTask> Tasks;
        /// <summary>
        /// The painting's horizon (row from the top, 1024×1536 painting pixels), for standing a person in it at the right
        /// size; 0 for an area without its painting yet. Both paintings share one camera: a metre is 0.625 px for every
        /// pixel below the horizon (StudioView.PersonHeight).
        /// </summary>
        public float Horizon;
        /// <summary>The floor row (from the top, painting pixels) whose person size the director takes on the home screen
        /// (he stands in front, in the bottom left corner, as tall as a person on this row of the painting).</summary>
        public float StandRow;
        public StudioArea(string name, params StudioTask[] tasks) { Name = name; Tasks = tasks; }
    }

    /// <summary>
    /// The meta game: every level won the first time earns a star (Progress); stars build the studio's tasks in order,
    /// area by area. Only the number of tasks built is stored (PlayerPrefs); the stars left are what was earned minus
    /// what those tasks cost, so the two can never disagree.
    /// </summary>
    public static class Studio
    {
        public const string Key = "Match3.StudioTasks";

        /// <summary>The demo's fifteen stars (one per level) build exactly the two painted areas: the backlot costs 7, the
        /// sound stage 8. The four areas after them are painted too but keep their old costs: the demo builds two.</summary>
        public static readonly IReadOnlyList<StudioArea> Areas = new[]
        {
            // Spots: the centre of each task's layer (match3-art area/area_backlot_layer_*_v01.png, 1024×1536).
            new StudioArea("Backlot",
                new StudioTask("Hang the studio sign", 1, "area_backlot_sign", 447f, 341f),
                new StudioTask("Set up the spotlights", 1, "area_backlot_spotlights", 124f, 639f),
                new StudioTask("Roll out the red carpet", 1, "area_backlot_carpet", 512f, 1129f),
                new StudioTask("Park the camera crane", 2, "area_backlot_crane", 864f, 632f),
                new StudioTask("Open the sound stage doors", 2, "area_backlot_doors", 444f, 552f))
            {
                // The 3 m roll-up door is 270 px at the wall's foot (row 712): 90 px a metre there, the eye 1.6 m up →
                // horizon at 712 − 144. He stands on the lot a few metres in front of the planters.
                Horizon = 568f, StandRow = 900f,
            },
            // Spots: the centre of each task's layer (match3-art area/area_soundstage_layer_*_v01.png, 1024×1536).
            new StudioArea("Sound Stage",
                new StudioTask("Hang the backdrop", 1, "area_soundstage_backdrop", 285f, 744f),
                new StudioTask("Lay the dolly track", 1, "area_soundstage_dolly_track", 194f, 1241f),
                new StudioTask("Rig the lighting grid", 2, "area_soundstage_lighting_grid", 532f, 484f),
                new StudioTask("Build the set walls", 2, "area_soundstage_set_walls", 787f, 743f),
                new StudioTask("Lights, camera, action", 2, "area_soundstage_camera", 772f, 1074f))
            {
                // The 1.6 m lamp on its stand is 165 px at the back wall (row 895): ≈100 px a metre, the eye 1.6 m up →
                // horizon at 895 − 160. He stands on the stage floor, mid-way to the camera.
                Horizon = 735f, StandRow = 1100f,
            },
            // The four areas after them (next-prompts §36–39): measured layer centres (the middle of each layer's alpha
            // box), horizons and stand rows from the art; their costs stay as they were (the demo builds two areas).
            new StudioArea("Costume Department",
                new StudioTask("Wheel in the costume racks", 2, "area_costume_racks", 296f, 944f),
                new StudioTask("Set up the mirrors", 2, "area_costume_mirrors", 843f, 680f),
                new StudioTask("Unpack the hats", 3, "area_costume_hats", 758f, 1026f),
                new StudioTask("Light the makeup chairs", 3, "area_costume_makeup", 244f, 566f),
                new StudioTask("Open the wardrobe", 3, "area_costume_wardrobe", 574f, 486f))
            {
                // The 1.8 m racks are 465 px in the foreground (their feet at row 1177).
                Horizon = 764f, StandRow = 1170f,
            },
            new StudioArea("Editing Suite",
                new StudioTask("Install the editing desk", 2, "area_editing_desk", 442f, 1062f),
                new StudioTask("Hang the film reels", 3, "area_editing_reels", 190f, 728f),
                new StudioTask("Power the monitors", 3, "area_editing_monitors", 865f, 898f),
                new StudioTask("Sort the film cans", 3, "area_editing_cans", 798f, 1252f),
                new StudioTask("Final cut", 4, "area_editing_finalcut", 600f, 624f))
            {
                // The ≈1.5 m monitor cart is 371 px (its foot at row 1083).
                Horizon = 690f, StandRow = 1100f,
            },
            new StudioArea("Red Carpet",
                new StudioTask("Put up the velvet ropes", 3, "area_redcarpet_ropes", 618f, 918f),
                new StudioTask("Set the photo wall", 3, "area_redcarpet_photowall", 127f, 615f),
                new StudioTask("Light the marquee", 3, "area_redcarpet_marquee", 606f, 379f),
                new StudioTask("Lay the long carpet", 4, "area_redcarpet_carpet", 603f, 1118f),
                new StudioTask("Open the doors", 4, "area_redcarpet_doors", 615f, 604f))
            {
                // The 3 m entrance door is 270 px (its foot at row 712), the backlot's camera.
                Horizon = 568f, StandRow = 900f,
            },
            new StudioArea("Premiere Theater",
                new StudioTask("Clean the screen", 3, "area_premiere_screen", 512f, 674f),
                new StudioTask("Fix the seats", 3, "area_premiere_seats", 571f, 1082f),
                new StudioTask("Fill the popcorn stand", 4, "area_premiere_popcorn", 918f, 894f),
                new StudioTask("Hang the curtains", 4, "area_premiere_curtains", 524f, 640f),
                new StudioTask("Premiere night", 5, "area_premiere_gala", 117f, 905f))
            {
                // The ≈1.9 m popcorn stand is 371 px (its foot at row 1080).
                Horizon = 770f, StandRow = 1100f,
            },
        };

        private static int TotalTasks
        {
            get
            {
                var n = 0;
                foreach (var a in Areas) n += a.Tasks.Count;
                return n;
            }
        }

        public static int TasksBuilt => Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, TotalTasks);

        public static int StarsEarned => Progress.Completed;

        public static int StarsSpent
        {
            get
            {
                var left = TasksBuilt;
                var spent = 0;
                foreach (var area in Areas)
                foreach (var task in area.Tasks)
                {
                    if (left-- <= 0) return spent;
                    spent += task.Cost;
                }
                return spent;
            }
        }

        /// <summary>The stars left: earned (plus the developer save's bonus, if on) minus what the built tasks cost.</summary>
        public static int Stars => Mathf.Max(0, StarsEarned + DevSave.Bonus - StarsSpent);

        /// <summary>The area being renovated: the one holding the next task, or the last area once everything is built.</summary>
        public static int AreaIndex
        {
            get
            {
                var left = TasksBuilt;
                for (var i = 0; i < Areas.Count; i++)
                {
                    if (left < Areas[i].Tasks.Count) return i;
                    left -= Areas[i].Tasks.Count;
                }
                return Areas.Count - 1;
            }
        }

        public static StudioArea CurrentArea => Areas[AreaIndex];

        /// <summary>How many of the current area's tasks are built.</summary>
        public static int BuiltInArea
        {
            get
            {
                var left = TasksBuilt;
                for (var i = 0; i < AreaIndex; i++) left -= Areas[i].Tasks.Count;
                return Mathf.Min(left, CurrentArea.Tasks.Count);
            }
        }

        /// <summary>The next task to build, or null once the whole studio is built.</summary>
        public static StudioTask NextTask => TasksBuilt >= TotalTasks ? null : CurrentArea.Tasks[BuiltInArea];

        public static bool CanBuild => NextTask != null && Stars >= NextTask.Cost;

        /// <summary>Builds the next task if there are stars for it.</summary>
        public static bool Build()
        {
            if (!CanBuild) return false;
            PlayerPrefs.SetInt(Key, TasksBuilt + 1);
            PlayerPrefs.Save();
            return true;
        }

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(Key);
            DevSave.Clear(); // a real save never keeps the developer's stars or Levels button
        }
    }
}
