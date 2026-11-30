using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NoRainbowAfter.AI;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace NoRainbowAfter.Editor
{
    /// <summary>
    /// Builder editor pembangun prefab arena parkir basemen Chapter 3, lorong pembuka + pintu pengunci,
    /// properti atmosferik basemen (pilar, kendaraan terbengkalai, barikade, genangan air, lampu darurat),
    /// serta baking ulang NavMeshData.
    ///
    /// [TEKNIS KODING]
    /// Dipecah menjadi 2 file partial class:
    /// 1. ChapterThreeArenaBuilder.cs (orkestrasi prefab, lorong pembuka, properti lingkungan, lemari, NavMesh)
    /// 2. ChapterThreeArenaBuilder.ArtAndVolume.cs (material URP/Lit basemen, remap FBX, volume Post-Processing)
    /// </summary>
    public static partial class ChapterThreeArenaBuilder
    {
        private const string ModelPath = "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterThree/ENV_C3_BasementParking.fbx";
        private const string TexDir = "Assets/_NoRainbowAfter/Art/Textures/ChapterThree/";
        private const string MatDir = "Assets/_NoRainbowAfter/Art/Materials/ChapterThree/";
        private const string NavPath = "Assets/_NoRainbowAfter/Art/Models/Environment/C3_ArenaNavigation.asset";
        private const string PrefabPath = "Assets/_NoRainbowAfter/Resources/ChapterThreeArena.prefab";
        private const float BarrierHalfExtent = 24.8f;
        private const float SouthWallZ = -26.0f;
        private const float CorridorLength = 11.2f;

        [MenuItem("No Rainbow After/Chapter 3/Rebuild Arena")]
        public static void Build()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory("Assets/_NoRainbowAfter/Resources");
            AssetDatabase.Refresh();

            var mats = PrepareMaterials();
            ConfigureModelImporter(mats);

            var root = new GameObject("ChapterThreeArena");
            try
            {
                var arena = root.AddComponent<ChapterThreeArena>();
                arena.ArenaHalfExtent = BarrierHalfExtent;

                var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                if (modelAsset == null)
                {
                    throw new FileNotFoundException("Missing expanded basement model at " + ModelPath);
                }

                var envInstance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
                envInstance.name = "ENV_C3_BasementParking";

                foreach (var renderer in envInstance.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.sharedMaterials = renderer.sharedMaterials
                        .Select(m => m != null && mats.TryGetValue(m.name, out var replacement) ? replacement : m)
                        .ToArray();
                }

                // Nonaktifkan dinding selatan & curb bawaan FBX agar bisa diganti bukaan pintu + lorong pembuka.
                DisableSouthPerimeterWall(envInstance);

                BuildFloorAndBarriers(root.transform);
                var flickerLights = new List<Light>();
                var flickerEmissives = new List<Renderer>();
                var hazardLights = new List<Light>();

                var entryDoor = BuildEntryCorridorAndDoor(root.transform, mats, flickerLights, flickerEmissives);
                var propsRoot = BuildEnvironmentProps(root.transform, mats, hazardLights);
                BuildChapterMemoryChaosProps(propsRoot.transform, mats);
                var patrolPoints = BuildWardrobes(root.transform, flickerLights, flickerEmissives, out var wardrobesRoot);
                BuildCeilingLights(root.transform, envInstance, flickerLights, flickerEmissives);
                AddBasementVolume(root.transform);

                // Pemain mulai di ujung belakang lorong pembuka menghadap satu-satunya pintu (+Z).
                var playerSpawn = new GameObject("C3_PlayerSpawn").transform;
                playerSpawn.SetParent(root.transform, false);
                playerSpawn.localPosition = new Vector3(0f, 0.08f, SouthWallZ - CorridorLength + 2.0f);
                playerSpawn.localRotation = Quaternion.identity;

                // Monster spawn di jalur tengah terbuka (jauh dari seluruh lemari, pilar, dan properti).
                var monsterSpawn = new GameObject("C3_MonsterSpawn").transform;
                monsterSpawn.SetParent(root.transform, false);
                monsterSpawn.localPosition = new Vector3(0f, 0.02f, 8.5f);
                monsterSpawn.localRotation = Quaternion.Euler(0f, 180f, 0f);

                arena.PlayerSpawn = playerSpawn;
                arena.MonsterSpawn = monsterSpawn;
                arena.EntryDoor = entryDoor;
                arena.PatrolWaypoints = patrolPoints.ToArray();
                arena.FlickerLights = flickerLights.ToArray();
                arena.FlickerEmissives = flickerEmissives.ToArray();
                arena.HazardLights = hazardLights.ToArray();
                arena.Navigation = BakeArenaNavMesh(wardrobesRoot, propsRoot);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log("[NRA] Built Chapter 3 basement arena with entry corridor, locking door, props & NavMesh.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void DisableSouthPerimeterWall(GameObject envInstance)
        {
            foreach (var r in envInstance.GetComponentsInChildren<MeshRenderer>(true))
            {
                Bounds b = r.bounds;
                bool isSouthWall = b.center.z < -23.5f && b.size.x > 20f;
                if (isSouthWall)
                {
                    r.gameObject.SetActive(false);
                }
            }
        }

        private static void BuildFloorAndBarriers(Transform root)
        {
            var floorColliderGo = new GameObject("C3_FloorCollider");
            floorColliderGo.transform.SetParent(root, false);
            floorColliderGo.transform.localPosition = new Vector3(0f, -0.25f, -6f);
            var floorBox = floorColliderGo.AddComponent<BoxCollider>();
            floorBox.size = new Vector3(56f, 0.5f, 70f);

            var barrierRoot = new GameObject("C3_InvisibleBarriers");
            barrierRoot.transform.SetParent(root, false);
            AddInvisibleBarrier(barrierRoot.transform, "C3_Barrier_North", new Vector3(0f, 2.25f, BarrierHalfExtent + 0.5f), new Vector3(52f, 4.5f, 1f));
            AddInvisibleBarrier(barrierRoot.transform, "C3_Barrier_East", new Vector3(BarrierHalfExtent + 0.5f, 2.25f, 0f), new Vector3(1f, 4.5f, 52f));
            AddInvisibleBarrier(barrierRoot.transform, "C3_Barrier_West", new Vector3(-(BarrierHalfExtent + 0.5f), 2.25f, 0f), new Vector3(1f, 4.5f, 52f));

            // Barrier selatan terbelah kiri-kanan sehingga celah pintu x = [-0.75..+0.75] dapat dilewati.
            AddInvisibleBarrier(barrierRoot.transform, "C3_Barrier_SouthLeft", new Vector3(-13.625f, 2.25f, SouthWallZ), new Vector3(25.75f, 4.5f, 0.6f));
            AddInvisibleBarrier(barrierRoot.transform, "C3_Barrier_SouthRight", new Vector3(13.625f, 2.25f, SouthWallZ), new Vector3(25.75f, 4.5f, 0.6f));
        }

        private static ChapterThreeEntryDoor BuildEntryCorridorAndDoor(
            Transform root,
            Dictionary<string, Material> mats,
            List<Light> flickerLights,
            List<Renderer> flickerEmissives)
        {
            var corridorRoot = new GameObject("C3_EntryCorridor");
            corridorRoot.transform.SetParent(root, false);

            Material wallMat = mats["C3_Wall"];
            Material floorMat = mats["C3_Floor"];
            Material ceilingMat = mats["C3_Ceiling"];
            Material trimMat = mats["C3_ConcreteTrim"];
            Material pipeMat = mats["C3_PipeRed"];
            Material doorMat = mats["C3_DoorMetal"];
            Material hazardMat = mats["C3_HazardYellow"];
            Material lightMat = mats["C3_LightEmissive"];
            Material redMat = mats["C3_EmergencyRed"];

            // 1. Dinding selatan arena dengan bukaan pintu tunggal (lebar 1.50m x tinggi 2.35m) di x = 0.
            CreateBox(corridorRoot.transform, "SouthWall_Left", new Vector3(-13.625f, 2.2f, SouthWallZ), new Vector3(25.75f, 4.4f, 0.5f), wallMat, true);
            CreateBox(corridorRoot.transform, "SouthWall_Right", new Vector3(13.625f, 2.2f, SouthWallZ), new Vector3(25.75f, 4.4f, 0.5f), wallMat, true);
            CreateBox(corridorRoot.transform, "SouthWall_Lintel", new Vector3(0f, 3.375f, SouthWallZ), new Vector3(1.50f, 2.05f, 0.5f), wallMat, true);

            // Kusen baja pintu & lampu penanda merah di atas ambang pintu.
            CreateBox(corridorRoot.transform, "DoorFrame_Left", new Vector3(-0.79f, 1.175f, SouthWallZ), new Vector3(0.09f, 2.35f, 0.58f), doorMat, true);
            CreateBox(corridorRoot.transform, "DoorFrame_Right", new Vector3(0.79f, 1.175f, SouthWallZ), new Vector3(0.09f, 2.35f, 0.58f), doorMat, true);
            CreateBox(corridorRoot.transform, "DoorFrame_Top", new Vector3(0f, 2.39f, SouthWallZ), new Vector3(1.68f, 0.10f, 0.58f), doorMat, true);

            CreateBox(corridorRoot.transform, "DoorSign_CorridorSide", new Vector3(0f, 2.62f, SouthWallZ - 0.28f), new Vector3(0.58f, 0.14f, 0.06f), redMat, false);
            CreateBox(corridorRoot.transform, "DoorSign_ArenaSide", new Vector3(0f, 2.62f, SouthWallZ + 0.28f), new Vector3(0.58f, 0.14f, 0.06f), redMat, false);
            CreatePointLight(corridorRoot.transform, "DoorRedGlow_Corridor", new Vector3(0f, 2.60f, SouthWallZ - 0.65f), new Color(0.95f, 0.16f, 0.12f), 1.15f, 5.2f);
            CreatePointLight(corridorRoot.transform, "DoorRedGlow_Arena", new Vector3(0f, 2.60f, SouthWallZ + 0.70f), new Color(0.95f, 0.16f, 0.12f), 1.05f, 6.5f);

            // 2. Lorong pembuka tertutup di sisi selatan (z = -26.0 hingga -37.2, lebar dalam 3.2m, tinggi 3.4m).
            float centerZ = SouthWallZ - CorridorLength * 0.5f;
            CreateBox(corridorRoot.transform, "Corridor_Floor", new Vector3(0f, -0.20f, centerZ), new Vector3(3.8f, 0.40f, CorridorLength + 0.6f), floorMat, false);
            CreateBox(corridorRoot.transform, "Corridor_Ceiling", new Vector3(0f, 3.60f, centerZ), new Vector3(3.8f, 0.40f, CorridorLength + 0.6f), ceilingMat, true);
            CreateBox(corridorRoot.transform, "Corridor_WallLeft", new Vector3(-1.80f, 1.70f, centerZ), new Vector3(0.40f, 3.60f, CorridorLength + 0.6f), wallMat, true);
            CreateBox(corridorRoot.transform, "Corridor_WallRight", new Vector3(1.80f, 1.70f, centerZ), new Vector3(0.40f, 3.60f, CorridorLength + 0.6f), wallMat, true);
            CreateBox(corridorRoot.transform, "Corridor_WallBack", new Vector3(0f, 1.70f, SouthWallZ - CorridorLength - 0.2f), new Vector3(4.0f, 3.60f, 0.40f), wallMat, true);

            // Trim dinding & pipa sprinkler atas lorong untuk kesatuan gaya dengan ruang basemen.
            CreateBox(corridorRoot.transform, "Corridor_CurbLeft", new Vector3(-1.52f, 0.11f, centerZ), new Vector3(0.16f, 0.22f, CorridorLength), trimMat, false);
            CreateBox(corridorRoot.transform, "Corridor_CurbRight", new Vector3(1.52f, 0.11f, centerZ), new Vector3(0.16f, 0.22f, CorridorLength), trimMat, false);
            CreateBox(corridorRoot.transform, "Corridor_PipeLeft", new Vector3(-1.20f, 3.18f, centerZ), new Vector3(0.09f, 0.09f, CorridorLength - 0.3f), pipeMat, false);
            CreateBox(corridorRoot.transform, "Corridor_PipeRight", new Vector3(1.20f, 3.18f, centerZ), new Vector3(0.09f, 0.09f, CorridorLength - 0.3f), pipeMat, false);

            // Dua lampu neon lorong redup (satu berkedip untuk ketegangan sebelum membuka pintu).
            float[] corridorLightZs = { SouthWallZ - 3.2f, SouthWallZ - 8.2f };
            for (int i = 0; i < corridorLightZs.Length; i++)
            {
                var box = CreateBox(corridorRoot.transform, $"Corridor_LightBox_{i}", new Vector3(0f, 3.36f, corridorLightZs[i]), new Vector3(1.25f, 0.08f, 0.26f), lightMat, false);
                var light = CreatePointLight(corridorRoot.transform, $"Corridor_Light_{i}", new Vector3(0f, 3.12f, corridorLightZs[i]), new Color(0.56f, 0.68f, 0.72f), i == 0 ? 1.55f : 1.15f, 7.8f);
                if (i == 0)
                {
                    flickerLights.Add(light);
                    flickerEmissives.Add(box.GetComponent<Renderer>());
                }
            }

            // 3. Pintu logam interaktif tunggal di z = -26.0 yang membanting & mengunci setelah dimasuki.
            var doorHost = new GameObject("C3_EntryDoor", typeof(ChapterThreeEntryDoor));
            doorHost.transform.SetParent(corridorRoot.transform, false);
            doorHost.transform.localPosition = new Vector3(0f, 0f, SouthWallZ);

            var hinge = new GameObject("DoorHinge").transform;
            hinge.SetParent(doorHost.transform, false);
            hinge.localPosition = new Vector3(-0.75f, 0f, 0f);

            CreateBox(hinge, "DoorLeaf", new Vector3(0.75f, 1.175f, 0f), new Vector3(1.50f, 2.35f, 0.08f), doorMat, true);
            CreateBox(hinge, "DoorPanel_Front", new Vector3(0.75f, 1.32f, -0.046f), new Vector3(1.12f, 1.48f, 0.014f), trimMat, false);
            CreateBox(hinge, "DoorPanel_Back", new Vector3(0.75f, 1.32f, 0.046f), new Vector3(1.12f, 1.48f, 0.014f), trimMat, false);
            CreateBox(hinge, "DoorHandle_Corridor", new Vector3(1.26f, 1.06f, -0.075f), new Vector3(0.20f, 0.045f, 0.08f), hazardMat, false);
            CreateBox(hinge, "DoorHandle_Arena", new Vector3(1.26f, 1.06f, 0.075f), new Vector3(0.20f, 0.045f, 0.08f), hazardMat, false);

            var sealObj = new GameObject("DoorSealCollider");
            sealObj.transform.SetParent(doorHost.transform, false);
            sealObj.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            var sealCollider = sealObj.AddComponent<BoxCollider>();
            sealCollider.size = new Vector3(1.62f, 2.45f, 0.36f);
            sealCollider.enabled = false;

            var entryDoor = doorHost.GetComponent<ChapterThreeEntryDoor>();
            entryDoor.DoorHinge = hinge;
            entryDoor.SealCollider = sealCollider;
            return entryDoor;
        }

        private static GameObject BuildEnvironmentProps(
            Transform root,
            Dictionary<string, Material> mats,
            List<Light> hazardLights)
        {
            var propsRoot = new GameObject("C3_EnvironmentProps");
            propsRoot.transform.SetParent(root, false);

            Material trimMat = mats["C3_ConcreteTrim"];
            Material hazardMat = mats["C3_HazardYellow"];
            Material doorMat = mats["C3_DoorMetal"];
            Material puddleMat = mats["C3_PuddleWater"];
            Material redMat = mats["C3_EmergencyRed"];

            // 1. Enam pilar beton struktural parkir dengan sabuk kuning-hitam hazard & bumper bawah.
            // Posisi menyisakan koridor tengah lebar 22m sehingga tidak menjadi lorong sempit.
            var pillarPositions = new Vector3[]
            {
                new Vector3(-11.0f, 0f, -12.0f),
                new Vector3( 11.0f, 0f, -12.0f),
                new Vector3(-11.0f, 0f,   0.0f),
                new Vector3( 11.0f, 0f,   0.0f),
                new Vector3(-11.0f, 0f,  12.0f),
                new Vector3( 11.0f, 0f,  12.0f),
            };

            for (int i = 0; i < pillarPositions.Length; i++)
            {
                var pillar = new GameObject($"C3_Pillar_{i + 1}");
                pillar.transform.SetParent(propsRoot.transform, false);
                pillar.transform.localPosition = pillarPositions[i];

                CreateBox(pillar.transform, "Column", new Vector3(0f, 2.2f, 0f), new Vector3(0.95f, 4.4f, 0.95f), trimMat, false);
                CreateBox(pillar.transform, "Plinth", new Vector3(0f, 0.18f, 0f), new Vector3(1.26f, 0.36f, 1.26f), trimMat, false);
                CreateBox(pillar.transform, "HazardBand", new Vector3(0f, 1.28f, 0f), new Vector3(0.99f, 0.44f, 0.99f), hazardMat, false);
                CreateBox(pillar.transform, "HazardStripe", new Vector3(0f, 1.28f, 0f), new Vector3(1.01f, 0.12f, 1.01f), doorMat, false);

                var col = pillar.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 2.2f, 0f);
                col.size = new Vector3(1.26f, 4.4f, 1.26f);
            }

            // 2. Kendaraan terbengkalai di sudut parkir (echo psikologis dari tragedi Bab II).
            PlacePropWithBoundsCollider(
                propsRoot.transform,
                "C3_AbandonedPatrolCar",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/SedanPatroli.fbx",
                new Vector3(-18.4f, 0f, 18.2f),
                142f,
                1.0f);

            // Lampu hazard oranye berkedip di dekat mobil terbengkalai menyorot lantai basah & kabut.
            var hazFront = CreatePointLight(propsRoot.transform, "C3_CarHazardFront", new Vector3(-16.4f, 0.85f, 16.4f), new Color(1.0f, 0.46f, 0.06f), 2.15f, 8.5f);
            var hazRear = CreatePointLight(propsRoot.transform, "C3_CarHazardRear", new Vector3(-20.2f, 0.85f, 20.0f), new Color(0.95f, 0.24f, 0.06f), 1.65f, 6.8f);
            hazardLights.Add(hazFront);
            hazardLights.Add(hazRear);

            PlacePropWithBoundsCollider(
                propsRoot.transform,
                "C3_AbandonedShuttle",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/PROP_TKPShuttle.fbx",
                new Vector3(18.5f, 0f, 14.5f),
                -164f,
                0.92f);
            CreatePointLight(propsRoot.transform, "C3_ShuttleTailGlow", new Vector3(17.8f, 1.15f, 18.4f), new Color(0.92f, 0.14f, 0.10f), 1.25f, 6.0f);

            // 3. Klaster barikade beton & peti kayu untuk pemecah ruang & gaya industrial.
            var barrierPlacements = new (Vector3 pos, float yaw)[]
            {
                (new Vector3(-12.6f, 0f, -12.0f),  88f),
                (new Vector3( 12.6f, 0f,   0.2f),  92f),
                (new Vector3(-19.5f, 0f,  -4.5f),  12f),
                (new Vector3( 19.6f, 0f,  -8.2f), -16f),
                (new Vector3( -3.4f, 0f,  12.4f),   5f),
            };
            for (int i = 0; i < barrierPlacements.Length; i++)
            {
                PlacePropWithBoundsCollider(
                    propsRoot.transform,
                    $"C3_ConcreteBarrier_{i + 1}",
                    "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/BetonPolisi.fbx",
                    barrierPlacements[i].pos,
                    barrierPlacements[i].yaw,
                    1.0f);
            }

            var cratePlacements = new (Vector3 pos, float yaw, float scale)[]
            {
                (new Vector3(-19.8f, 0f, -11.5f),  24f, 1.05f),
                (new Vector3(-19.2f, 0f, -10.2f), -12f, 0.88f),
                (new Vector3( 19.4f, 0f,  -2.2f),  38f, 1.00f),
                (new Vector3( 10.6f, 0f,  13.8f),  15f, 0.92f),
                (new Vector3( -9.5f, 0f,   1.4f), -28f, 0.90f),
            };
            for (int i = 0; i < cratePlacements.Length; i++)
            {
                PlacePropWithBoundsCollider(
                    propsRoot.transform,
                    $"C3_WoodenCrate_{i + 1}",
                    "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/PetiKayu.fbx",
                    cratePlacements[i].pos,
                    cratePlacements[i].yaw,
                    cratePlacements[i].scale);
            }

            // 4. Genangan air gelap reflektif (Smoothness 0.95) menangkap sorot neon & hazard.
            var puddles = new (Vector3 pos, float rx, float rz)[]
            {
                (new Vector3(  0.6f, 0.008f, -18.5f), 2.8f, 2.1f),
                (new Vector3( -7.2f, 0.008f,  -6.4f), 3.4f, 2.4f),
                (new Vector3(  6.5f, 0.008f,  -2.8f), 2.9f, 2.2f),
                (new Vector3( -5.4f, 0.008f,   8.2f), 3.6f, 2.5f),
                (new Vector3(  8.8f, 0.008f,  10.4f), 2.7f, 2.3f),
                (new Vector3(-14.6f, 0.008f,  14.8f), 3.8f, 3.0f),
            };
            for (int i = 0; i < puddles.Length; i++)
            {
                var puddle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                puddle.name = $"C3_WaterPuddle_{i + 1}";
                puddle.transform.SetParent(propsRoot.transform, false);
                puddle.transform.localPosition = puddles[i].pos;
                puddle.transform.localScale = new Vector3(puddles[i].rx, 0.003f, puddles[i].rz);
                Object.DestroyImmediate(puddle.GetComponent<Collider>());
                puddle.GetComponent<Renderer>().sharedMaterial = puddleMat;
            }

            // 5. Lampu darurat dinding merah redup untuk kontras warna sinematik di kabut basemen.
            var emergencyWallLights = new (Vector3 fixturePos, Vector3 lightOffset, Vector3 size)[]
            {
                (new Vector3(  0.0f, 3.1f,  25.65f), new Vector3( 0f, -0.1f, -0.6f), new Vector3(0.48f, 0.16f, 0.10f)),
                (new Vector3(-25.65f, 3.1f,  0.0f),  new Vector3( 0.6f, -0.1f, 0f),  new Vector3(0.10f, 0.16f, 0.48f)),
                (new Vector3( 25.65f, 3.1f,  0.0f),  new Vector3(-0.6f, -0.1f, 0f),  new Vector3(0.10f, 0.16f, 0.48f)),
            };
            for (int i = 0; i < emergencyWallLights.Length; i++)
            {
                var item = emergencyWallLights[i];
                CreateBox(propsRoot.transform, $"C3_EmergencyFixture_{i + 1}", item.fixturePos, item.size, redMat, false);
                CreatePointLight(propsRoot.transform, $"C3_EmergencyLight_{i + 1}", item.fixturePos + item.lightOffset, new Color(0.95f, 0.14f, 0.12f), 1.05f, 8.2f);
            }

            return propsRoot;
        }

        /// <summary>
        /// Memasukkan potongan kenangan dari Chapter 1 & Chapter 2 (laptop, tas Azril, disarray kamar kos,
        /// halte pasar, lapak terguling, muatan pasar, foto wisuda, dan puluhan lembar kertas/slip berserakan)
        /// untuk menciptakan nuansa psikologis yang kacau namun tetap menjaga koridor kejar tengah bersih.
        /// </summary>
        private static void BuildChapterMemoryChaosProps(Transform propsRoot, Dictionary<string, Material> mats)
        {
            var chaosRoot = new GameObject("C3_MemoryChaos");
            chaosRoot.transform.SetParent(propsRoot, false);

            // 1. Aset Chapter 2 (punya BoxCollider bersih untuk NavMesh obstacle, ditaruh di sayap luar arena).
            PlacePropWithBoundsCollider(
                chaosRoot.transform,
                "C3_C2_HaltePasar",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/HaltePasar.fbx",
                new Vector3(19.2f, 0f, -15.5f),
                -115f,
                0.88f);

            PlacePropWithBoundsCollider(
                chaosRoot.transform,
                "C3_C2_LapakBumbu_Tilted",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/LapakBumbu.fbx",
                new Vector3(-19.2f, 0f, 2.8f),
                68f,
                0.85f,
                new Vector3(0f, 68f, 14f));

            PlacePropWithBoundsCollider(
                chaosRoot.transform,
                "C3_C2_LapakIkan_Tilted",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/LapakIkan.fbx",
                new Vector3(18.6f, 0f, 3.2f),
                -74f,
                0.85f,
                new Vector3(0f, -74f, -11f));

            PlacePropWithBoundsCollider(
                chaosRoot.transform,
                "C3_C2_MuatanPasar_1",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/MuatanPasar.fbx",
                new Vector3(-12.6f, 0f, 12.2f),
                32f,
                0.95f);

            PlacePropWithBoundsCollider(
                chaosRoot.transform,
                "C3_C2_MuatanPasar_2",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/MuatanPasar.fbx",
                new Vector3(12.8f, 0f, -11.4f),
                -48f,
                0.92f);

            // 2. Properti kacau Chapter 1 & 2 tanpa collider agar pemain/monster tidak pernah tersangkut.
            PlaceDecorativeProp(
                chaosRoot.transform,
                "C3_C2_TasAzril_1",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/TasRaka.fbx",
                new Vector3(-8.8f, 0f, -13.6f),
                new Vector3(14f, 42f, -22f),
                1.05f);
            PlaceDecorativeProp(
                chaosRoot.transform,
                "C3_C2_TasAzril_2",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/TasRaka.fbx",
                new Vector3(9.4f, 0f, 2.4f),
                new Vector3(-18f, -118f, 34f),
                1.0f);

            PlaceDecorativeProp(
                chaosRoot.transform,
                "C3_C1_Laptop_1",
                "Assets/_NoRainbowAfter/Art/Models/Props/PROP_RakaLaptop.fbx",
                new Vector3(-9.2f, 0.02f, -10.8f),
                new Vector3(0f, 35f, 8f),
                1.15f);
            PlaceDecorativeProp(
                chaosRoot.transform,
                "C3_C1_Laptop_2",
                "Assets/_NoRainbowAfter/Art/Models/Props/PROP_RakaLaptop.fbx",
                new Vector3(9.8f, 0.02f, 11.2f),
                new Vector3(6f, -142f, -12f),
                1.12f);

            var disarraySpots = new (Vector3 pos, float yaw)[]
            {
                (new Vector3( -8.5f, 0f, -12.0f),   25f),
                (new Vector3(  8.8f, 0f,  -9.8f),  145f),
                (new Vector3( -9.4f, 0f,   2.2f),  -62f),
                (new Vector3(  9.2f, 0f,   9.6f),  112f),
                (new Vector3( -4.2f, 0f, -21.2f),   15f),
                (new Vector3(  5.2f, 0f,  15.5f), -130f),
            };
            for (int i = 0; i < disarraySpots.Length; i++)
            {
                PlaceDecorativeProp(
                    chaosRoot.transform,
                    $"C3_C1_RoomDisarray_{i + 1}",
                    "Assets/_NoRainbowAfter/Art/Models/Environment/ENV_C1_RoomDisarray.fbx",
                    disarraySpots[i].pos,
                    new Vector3(0f, disarraySpots[i].yaw, 0f),
                    1.0f);
            }

            // 3. Foto wisuda Azril & Ella terjatuh miring di lantai.
            var portrait = Resources.Load<Texture2D>("ChapterTwoArt/T_RakaEllaPhoto");
            if (portrait != null)
            {
                var photoMat = CreateOrUpdateMat("C3_FallenPhoto", Shader.Find("Universal Render Pipeline/Lit"),
                    new Color(0.55f, 0.58f, 0.62f), 0.25f, 0f, null, null, 0f, 1f);
                photoMat.SetTexture("_BaseMap", portrait);
                EditorUtility.SetDirty(photoMat);

                var photoSpots = new (Vector3 pos, float yaw)[]
                {
                    (new Vector3( 2.1f, 0.015f, -21.8f),  28f),
                    (new Vector3(-9.6f, 0.015f, -11.4f), -54f),
                    (new Vector3( 9.5f, 0.015f,  11.8f), 118f),
                };
                for (int i = 0; i < photoSpots.Length; i++)
                {
                    var photo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    photo.name = $"C3_FallenGraduationPhoto_{i + 1}";
                    photo.transform.SetParent(chaosRoot.transform, false);
                    photo.transform.localPosition = photoSpots[i].pos;
                    photo.transform.localRotation = Quaternion.Euler(90f, photoSpots[i].yaw, 0f);
                    photo.transform.localScale = new Vector3(0.32f, 0.32f, 1f);
                    Object.DestroyImmediate(photo.GetComponent<Collider>());
                    photo.GetComponent<Renderer>().sharedMaterial = photoMat;
                }
            }

            // 4. Hujan kertas & catatan berserakan kacau di seluruh lantai basemen & lorong (0 collider).
            var paperMatA = AssetDatabase.LoadAssetAtPath<Material>("Assets/_NoRainbowAfter/Art/Materials/KosAtmosphere/MAT_H_Paper.mat");
            var paperMatB = AssetDatabase.LoadAssetAtPath<Material>("Assets/_NoRainbowAfter/Art/Materials/ChapterTwo/C2_Paper.mat");
            if (paperMatA == null) paperMatA = mats["C3_LanePaint"];
            if (paperMatB == null) paperMatB = paperMatA;

            var rng = new System.Random(202612);
            const int totalPapers = 95;
            for (int i = 0; i < totalPapers; i++)
            {
                float px;
                float pz;
                if (i < 10)
                {
                    px = ((float)rng.NextDouble() * 2f - 1f) * 1.15f;
                    pz = SouthWallZ - 1.2f - (float)rng.NextDouble() * (CorridorLength - 2.6f);
                }
                else
                {
                    px = ((float)rng.NextDouble() * 2f - 1f) * 21.5f;
                    pz = ((float)rng.NextDouble() * 2f - 1f) * 21.5f;
                }

                float py = 0.012f + (float)rng.NextDouble() * 0.014f;
                float yaw = (float)rng.NextDouble() * 360f;
                float tiltX = 90f + ((float)rng.NextDouble() * 2f - 1f) * 7f;
                float tiltZ = ((float)rng.NextDouble() * 2f - 1f) * 7f;
                float w = 0.20f + (float)rng.NextDouble() * 0.14f;
                float h = 0.28f + (float)rng.NextDouble() * 0.16f;

                var sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
                sheet.name = $"C3_ChaosPaper_{i + 1:00}";
                sheet.transform.SetParent(chaosRoot.transform, false);
                sheet.transform.localPosition = new Vector3(px, py, pz);
                sheet.transform.localRotation = Quaternion.Euler(tiltX, yaw, tiltZ);
                sheet.transform.localScale = new Vector3(w, h, 1f);
                Object.DestroyImmediate(sheet.GetComponent<Collider>());
                sheet.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? paperMatA : paperMatB;
            }
        }

        private static void PlaceDecorativeProp(
            Transform parent,
            string instanceName,
            string assetPath,
            Vector3 localPos,
            Vector3 eulerAngles,
            float uniformScale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null)
            {
                return;
            }

            var holder = new GameObject(instanceName);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;
            holder.transform.localRotation = Quaternion.Euler(eulerAngles);

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder.transform);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one * uniformScale;

            foreach (var col in visual.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(col);
            }
        }

        private static void PlacePropWithBoundsCollider(
            Transform parent,
            string instanceName,
            string assetPath,
            Vector3 localPos,
            float yaw,
            float uniformScale,
            Vector3? customEuler = null)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null)
            {
                return;
            }

            var holder = new GameObject(instanceName);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;
            holder.transform.localRotation = Quaternion.Euler(customEuler ?? new Vector3(0f, yaw, 0f));

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder.transform);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one * uniformScale;

            // Lepas collider bawan mesh agar kita bisa memakai satu BoxCollider bersih (tanpa snag & cocok NavMesh).
            foreach (var col in visual.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(col);
            }

            var renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                // Hitung bounds lokal sebelum rotasi holder agar BoxCollider pas mengikuti orientasi properti.
                Quaternion savedRot = holder.transform.localRotation;
                holder.transform.localRotation = Quaternion.identity;
                Bounds combined = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    combined.Encapsulate(renderers[i].bounds);
                }

                // Pastikan bagian dasar prop menapak lantai y = 0.
                float bottomOffset = -combined.min.y;
                if (Mathf.Abs(bottomOffset) > 0.005f)
                {
                    visual.transform.localPosition += new Vector3(0f, bottomOffset, 0f);
                    combined.center += new Vector3(0f, bottomOffset, 0f);
                }

                var box = holder.AddComponent<BoxCollider>();
                box.center = holder.transform.InverseTransformPoint(combined.center);
                box.size = new Vector3(
                    Mathf.Max(0.4f, combined.size.x),
                    Mathf.Max(0.4f, combined.size.y),
                    Mathf.Max(0.4f, combined.size.z));
                holder.transform.localRotation = savedRot;

                // Bila ada kemiringan customEuler (tilted), sesuaikan ketinggian holder agar sudut terbawah tetap menapak lantai.
                if (customEuler.HasValue)
                {
                    Bounds tilted = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++)
                    {
                        tilted.Encapsulate(renderers[i].bounds);
                    }
                    float tiltLift = -tilted.min.y;
                    if (Mathf.Abs(tiltLift) > 0.005f)
                    {
                        holder.transform.localPosition += new Vector3(0f, tiltLift, 0f);
                    }
                }
            }
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (!withCollider)
            {
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            if (mat != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = mat;
            }
            return go;
        }

        private static List<Transform> BuildWardrobes(
            Transform root,
            List<Light> flickerLights,
            List<Renderer> flickerEmissives,
            out GameObject wardrobesRoot)
        {
            wardrobesRoot = new GameObject("C3_HidingWardrobes");
            wardrobesRoot.transform.SetParent(root, false);

            var woodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_NoRainbowAfter/Art/Materials/KosAtmosphere/MAT_H_Wood.mat");
            var wardrobePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_NoRainbowAfter/Art/Models/Environment/PROP_C1_HidingWardrobe.fbx");

            // Wardrobe 6 digeser ke (-7.5, -19.0) agar garis pandang dari pintu masuk (x=0, z=-26) terbuka ke arena.
            var spots = new (Vector3 pos, float yaw)[]
            {
                (new Vector3(-15.5f, 0f, -15.5f),   45f),
                (new Vector3( 15.5f, 0f, -15.5f),  -45f),
                (new Vector3( 16.5f, 0f,   5.5f), -110f),
                (new Vector3(-16.5f, 0f,   6.5f),  110f),
                (new Vector3(  0.0f, 0f,  19.5f),  180f),
                (new Vector3( -7.5f, 0f, -19.0f),   20f),
            };

            var patrolPoints = new List<Transform>();
            for (int i = 0; i < spots.Length; i++)
            {
                var spot = spots[i];
                var holder = new GameObject($"C3_Wardrobe_{i + 1}");
                holder.transform.SetParent(wardrobesRoot.transform, false);
                holder.transform.localPosition = spot.pos;
                holder.transform.localRotation = Quaternion.Euler(0f, spot.yaw, 0f);

                if (wardrobePrefab != null)
                {
                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(wardrobePrefab, holder.transform);
                    visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * visual.transform.localRotation;
                    foreach (var r in visual.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (woodMat != null) r.sharedMaterial = woodMat;
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            r.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                        }
                    }
                }

                holder.AddComponent<HidingWardrobe>();
                var door = holder.AddComponent<BoxCollider>();
                door.center = new Vector3(0f, 1.15f, -0.61f);
                door.size = new Vector3(1.42f, 2.3f, 0.065f);

                var wardLight = CreatePointLight(holder.transform, "WardrobeGlow", new Vector3(0f, 2.95f, -0.8f),
                    new Color(0.56f, 0.72f, 0.70f), 1.45f, 6.5f);
                if (i % 2 == 1)
                {
                    flickerLights.Add(wardLight);
                    flickerEmissives.Add(null);
                }

                var wp = new GameObject($"C3_PatrolPoint_{i + 1}").transform;
                wp.SetParent(root, false);
                wp.localPosition = new Vector3(spot.pos.x * 0.55f, 0f, spot.pos.z * 0.65f);
                patrolPoints.Add(wp);
            }
            return patrolPoints;
        }

        private static void BuildCeilingLights(Transform root, GameObject envInstance,
            List<Light> flickerLights, List<Renderer> flickerEmissives)
        {
            var lightBoxes = envInstance.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.name.StartsWith("C3_CeilingLightBox", StringComparison.Ordinal))
                .ToArray();

            for (int i = 0; i < lightBoxes.Length; i++)
            {
                Vector3 p = root.InverseTransformPoint(lightBoxes[i].bounds.center);
                bool centerFixture = Mathf.Abs(p.x) < 1f && Mathf.Abs(p.z) < 1f;
                var ceilingLight = CreatePointLight(
                    root,
                    $"C3_CeilingLight_{i}",
                    new Vector3(p.x, 4.05f, p.z),
                    centerFixture ? new Color(0.68f, 0.76f, 0.78f) : new Color(0.52f, 0.62f, 0.68f),
                    centerFixture ? 2.4f : 1.55f,
                    12.5f);

                if (i % 3 == 0)
                {
                    flickerLights.Add(ceilingLight);
                    flickerEmissives.Add(lightBoxes[i]);
                }
            }
        }

        private static NavMeshData BakeArenaNavMesh(GameObject wardrobesRoot, GameObject propsRoot)
        {
            // Area walkable hanya mencakup ruangan utama (bukan lorong pembuka) agar monster tidak keluar ke lorong.
            var sources = new List<NavMeshBuildSource>
            {
                new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    size = new Vector3(49.2f, 0.5f, 49.2f),
                    transform = Matrix4x4.TRS(new Vector3(0f, -0.25f, 0f), Quaternion.identity, Vector3.one),
                    area = 0
                }
            };

            AddObstacleBoxes(sources, wardrobesRoot);
            AddObstacleBoxes(sources, propsRoot);

            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = 0.25f;
            settings.agentHeight = 1.8f;
            settings.agentClimb = 0.25f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.12f;

            var nav = NavMeshBuilder.BuildNavMeshData(
                settings,
                sources,
                new Bounds(new Vector3(0f, 1.5f, 0f), new Vector3(54f, 8f, 54f)),
                Vector3.zero,
                Quaternion.identity);
            if (nav == null)
            {
                throw new InvalidOperationException("Chapter 3 NavMesh bake failed.");
            }

            var existingNav = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavPath);
            if (existingNav != null)
            {
                EditorUtility.CopySerialized(nav, existingNav);
                Object.DestroyImmediate(nav);
                EditorUtility.SetDirty(existingNav);
                return existingNav;
            }

            AssetDatabase.CreateAsset(nav, NavPath);
            return nav;
        }

        private static void AddObstacleBoxes(List<NavMeshBuildSource> sources, GameObject container)
        {
            if (container == null)
            {
                return;
            }
            foreach (var box in container.GetComponentsInChildren<BoxCollider>(true))
            {
                if (!box.enabled || box.isTrigger)
                {
                    continue;
                }
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    size = box.size,
                    transform = Matrix4x4.TRS(
                        box.transform.TransformPoint(box.center),
                        box.transform.rotation,
                        box.transform.lossyScale),
                    area = 1
                });
            }
        }
    }
}
