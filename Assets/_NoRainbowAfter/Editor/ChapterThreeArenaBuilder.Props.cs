using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NoRainbowAfter.Editor
{
    /// <summary>
    /// Penempatan properti basemen (pilar beton hazard, kendaraan terbengkalai, barikade,
    /// genangan air reflektif, lampu darurat) dan fragmen kenangan Chapter 1 &amp; 2
    /// pada ChapterThreeArenaBuilder.
    ///
    /// [GRAFIKA KOMPUTER]
    /// - Genangan air menggunakan Smoothness 0.95 (URP/Lit) untuk memantulkan sorot neon &amp; lampu hazard.
    /// - 95 lembar kertas berserakan disebar secara deterministik dengan PRNG ber-seed tetap (202612)
    ///   tanpa collider agar mesh tidak memengaruhi NavMesh maupun tabrakan pemain.
    /// - PlacePropWithBoundsCollider mengganti collider bawaan mesh dengan satu BoxCollider
    ///   yang pas mengikuti bounds lokal agar NavMesh obstacle rapi dan anti-tersangkut.
    /// </summary>
    public static partial class ChapterThreeArenaBuilder
    {
        // =========================================================================
        // Properti Struktural Basemen (Pilar, Kendaraan, Barikade, Genangan)
        // =========================================================================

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

        // =========================================================================
        // Fragmen Kenangan Kacau Chapter 1 & 2 (Memory Chaos Props)
        // =========================================================================

        private static void BuildChapterMemoryChaosProps(Transform propsRoot, Dictionary<string, Material> mats)
        {
            var chaosRoot = new GameObject("C3_MemoryChaos");
            chaosRoot.transform.SetParent(propsRoot, false);

            // 1. Aset Chapter 2 (punya BoxCollider bersih untuk NavMesh obstacle, ditaruh di sayap luar arena).
            PlacePropWithBoundsCollider(chaosRoot.transform, "C3_C2_HaltePasar",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/HaltePasar.fbx",
                new Vector3(19.2f, 0f, -15.5f), -115f, 0.88f);
            PlacePropWithBoundsCollider(chaosRoot.transform, "C3_C2_LapakBumbu_Tilted",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/LapakBumbu.fbx",
                new Vector3(-19.2f, 0f, 2.8f), 68f, 0.85f, new Vector3(0f, 68f, 14f));
            PlacePropWithBoundsCollider(chaosRoot.transform, "C3_C2_LapakIkan_Tilted",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/LapakIkan.fbx",
                new Vector3(18.6f, 0f, 3.2f), -74f, 0.85f, new Vector3(0f, -74f, -11f));
            PlacePropWithBoundsCollider(chaosRoot.transform, "C3_C2_MuatanPasar_1",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/MuatanPasar.fbx",
                new Vector3(-12.6f, 0f, 12.2f), 32f, 0.95f);
            PlacePropWithBoundsCollider(chaosRoot.transform, "C3_C2_MuatanPasar_2",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/MuatanPasar.fbx",
                new Vector3(12.8f, 0f, -11.4f), -48f, 0.92f);

            // 2. Properti kacau Chapter 1 & 2 tanpa collider agar pemain/monster tidak pernah tersangkut.
            PlaceDecorativeProp(chaosRoot.transform, "C3_C2_TasAzril_1",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/TasRaka.fbx",
                new Vector3(-8.8f, 0f, -13.6f), new Vector3(14f, 42f, -22f), 1.05f);
            PlaceDecorativeProp(chaosRoot.transform, "C3_C2_TasAzril_2",
                "Assets/_NoRainbowAfter/Art/Models/Environment/ChapterTwo/TasRaka.fbx",
                new Vector3(9.4f, 0f, 2.4f), new Vector3(-18f, -118f, 34f), 1.0f);
            PlaceDecorativeProp(chaosRoot.transform, "C3_C1_Laptop_1",
                "Assets/_NoRainbowAfter/Art/Models/Props/PROP_RakaLaptop.fbx",
                new Vector3(-9.2f, 0.02f, -10.8f), new Vector3(0f, 35f, 8f), 1.15f);
            PlaceDecorativeProp(chaosRoot.transform, "C3_C1_Laptop_2",
                "Assets/_NoRainbowAfter/Art/Models/Props/PROP_RakaLaptop.fbx",
                new Vector3(9.8f, 0.02f, 11.2f), new Vector3(6f, -142f, -12f), 1.12f);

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
                PlaceDecorativeProp(chaosRoot.transform, $"C3_C1_RoomDisarray_{i + 1}",
                    "Assets/_NoRainbowAfter/Art/Models/Environment/ENV_C1_RoomDisarray.fbx",
                    disarraySpots[i].pos, new Vector3(0f, disarraySpots[i].yaw, 0f), 1.0f);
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
                float px = i < 10
                    ? ((float)rng.NextDouble() * 2f - 1f) * 1.15f
                    : ((float)rng.NextDouble() * 2f - 1f) * 21.5f;
                float pz = i < 10
                    ? SouthWallZ - 1.2f - (float)rng.NextDouble() * (CorridorLength - 2.6f)
                    : ((float)rng.NextDouble() * 2f - 1f) * 21.5f;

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

        // =========================================================================
        // Helper Penempatan Properti & Box Primitif
        // =========================================================================

        private static void PlaceDecorativeProp(Transform parent, string instanceName, string assetPath,
            Vector3 localPos, Vector3 eulerAngles, float uniformScale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null) return;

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

        private static void PlacePropWithBoundsCollider(Transform parent, string instanceName, string assetPath,
            Vector3 localPos, float yaw, float uniformScale, Vector3? customEuler = null)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null) return;

            var holder = new GameObject(instanceName);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;
            holder.transform.localRotation = Quaternion.Euler(customEuler ?? new Vector3(0f, yaw, 0f));

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder.transform);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one * uniformScale;

            // Lepas collider bawaan mesh agar kita bisa memakai satu BoxCollider bersih (tanpa snag & cocok NavMesh).
            foreach (var col in visual.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(col);
            }

            var renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            // Hitung bounds lokal sebelum rotasi holder agar BoxCollider pas mengikuti orientasi properti.
            Quaternion savedRot = holder.transform.localRotation;
            holder.transform.localRotation = Quaternion.identity;
            Bounds combined = ComputeCombinedBounds(renderers);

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
                Bounds tilted = ComputeCombinedBounds(renderers);
                float tiltLift = -tilted.min.y;
                if (Mathf.Abs(tiltLift) > 0.005f)
                {
                    holder.transform.localPosition += new Vector3(0f, tiltLift, 0f);
                }
            }
        }

        private static Bounds ComputeCombinedBounds(Renderer[] renderers)
        {
            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combined.Encapsulate(renderers[i].bounds);
            }
            return combined;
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
    }
}
