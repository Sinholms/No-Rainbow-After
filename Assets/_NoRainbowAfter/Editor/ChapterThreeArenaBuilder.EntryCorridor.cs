using System.Collections.Generic;
using NoRainbowAfter.AI;
using UnityEngine;

namespace NoRainbowAfter.Editor
{
    /// <summary>
    /// Konstruksi dinding selatan dengan bukaan pintu tunggal, lorong pembuka 11.2 meter,
    /// lampu neon berkedip lorong, serta pintu baja pengunci ChapterThreeEntryDoor
    /// pada ChapterThreeArenaBuilder.
    /// </summary>
    public static partial class ChapterThreeArenaBuilder
    {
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
    }
}
