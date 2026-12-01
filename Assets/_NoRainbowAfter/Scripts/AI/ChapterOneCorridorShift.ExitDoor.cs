using NoRainbowAfter.Interaction;
using NoRainbowAfter.Narrative;
using UnityEngine;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Pembangun properti pintu keluar di ujung lorong horor Chapter 1
    /// (daun pintu, kusen, gagang, dan lampu penunjuk) pada ChapterOneCorridorShift.
    /// </summary>
    public sealed partial class ChapterOneCorridorShift
    {
        // =========================================================================
        // Konstruksi Pintu Keluar Ujung Lorong Chapter 1
        // =========================================================================

        private void CreateExitDoor()
        {
            var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
            door.name = "C1_ExitDoor";
            door.transform.SetParent(Corridor.transform, false);
            door.transform.localPosition = new Vector3(18.6f, 1.1f, 0.81f);
            door.transform.localScale = new Vector3(1.15f, 2.2f, .06f);

            var wardrobe = Corridor.GetComponentInChildren<HidingWardrobe>(true);
            var source = wardrobe != null ? wardrobe.GetComponentInChildren<Renderer>(true) : null;
            Material frameMat = source != null ? source.sharedMaterial : null;
            if (frameMat != null)
            {
                door.GetComponent<Renderer>().sharedMaterial = frameMat;
            }
            door.AddComponent<ChapterOneExitDoor>().Initialize(this, director);

            CreateDoorFramePiece("C1_ExitJamb_L", new Vector3(18.6f - 0.615f, 1.12f, 0.82f), new Vector3(0.08f, 2.24f, 0.08f), frameMat);
            CreateDoorFramePiece("C1_ExitJamb_R", new Vector3(18.6f + 0.615f, 1.12f, 0.82f), new Vector3(0.08f, 2.24f, 0.08f), frameMat);
            CreateDoorFramePiece("C1_ExitJamb_Top", new Vector3(18.6f, 2.24f, 0.82f), new Vector3(1.31f, 0.08f, 0.08f), frameMat);

            var handle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            handle.name = "Handle";
            handle.transform.SetParent(door.transform, false);
            handle.transform.localPosition = new Vector3(.35f, -.03f, .95f);
            handle.transform.localScale = new Vector3(.065f, .035f, .65f);
            Destroy(handle.GetComponent<Collider>());

            var lamp = new GameObject("Exit Light");
            lamp.transform.SetParent(Corridor.transform, false);
            lamp.transform.localPosition = new Vector3(18.6f, 2.35f, 1.18f);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(.75f, .87f, 1f);
            light.range = 3f;
            light.intensity = 1.4f;
        }

        private void CreateDoorFramePiece(string pieceName, Vector3 localPos, Vector3 localScale, Material material)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = pieceName;
            piece.transform.SetParent(Corridor.transform, false);
            piece.transform.localPosition = localPos;
            piece.transform.localScale = localScale;
            if (material != null)
            {
                piece.GetComponent<Renderer>().sharedMaterial = material;
            }
            Destroy(piece.GetComponent<Collider>());
        }
    }

    /// <summary>Pintu keluar lorong horor Chapter 1 yang terbuka setelah encounter terselesaikan.</summary>
    public sealed class ChapterOneExitDoor : MonoBehaviour, IInteractable
    {
        private ChapterOneCorridorShift shift;
        private ChapterDirector director;

        public string StableId => "INT_C1_EXIT";
        public string DisplayName => "Pintu keluar";
        public string Prompt => director != null && director.BeatIndex >= 6
            ? "Buka pintu keluar"
            : "Pintu terkunci — lolos dari bayangan";

        public void Initialize(ChapterOneCorridorShift owner, ChapterDirector story)
        {
            shift = owner;
            director = story;
        }

        public void SetFocused(bool focused) { }

        public void Interact(PlayerInteractor interactor) => shift?.UseExit();
    }
}
