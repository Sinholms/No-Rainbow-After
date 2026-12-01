using System;
using UnityEngine;

namespace NoRainbowAfter.AI
{
    /// <summary>
    /// Pemasangan dan pengikatan rig animasi deterministik (hero rig ACT_Shadow_Raka atau fallback
    /// C1ShadowMotion) ke wrapper visual monster pada ShadowMotionPlayback.
    /// </summary>
    public sealed partial class ShadowMotionPlayback
    {
        // =========================================================================
        // Pemasangan Rig Hero & Fallback C1ShadowMotion
        // =========================================================================

        public static ShadowMotionPlayback Attach(Transform wrapper)
        {
            ShadowMotionPlayback hero = TryAttachHeroRig(wrapper);
            if (hero != null)
            {
                return hero;
            }

            var existing = wrapper.GetComponentInChildren<ShadowMotionPlayback>(true);
            if (existing != null)
            {
                return existing;
            }

            return InstantiateFallbackMotionRig(wrapper);
        }

        private static ShadowMotionPlayback TryAttachHeroRig(Transform wrapper)
        {
            // Utamakan rig Azril yang terlihat; jangan membuat rig duplikat tersembunyi.
            foreach (var animator in wrapper.GetComponentsInChildren<Animator>(true))
            {
                if (animator.runtimeAnimatorController == null || !animator.name.StartsWith("ACT_Shadow_Raka"))
                {
                    continue;
                }
                var hero = animator.GetComponent<ShadowMotionPlayback>();
                if (hero != null)
                {
                    return hero;
                }

                hero = animator.gameObject.AddComponent<ShadowMotionPlayback>();
                hero.IsHero = true;
                hero.facingRoot = wrapper.parent;
                hero.rootPosition = animator.transform.localPosition;
                hero.rootRotation = animator.transform.localRotation;
                hero.rootScale = animator.transform.localScale;

                BindHeroClipsAndBones(hero, animator);

                hero.poseBones = hero.GetComponentsInChildren<Transform>(true);
                hero.blendRotations = new Quaternion[hero.poseBones.Length];
                hero.blendPositions = new Vector3[hero.poseBones.Length];

                // Sample langsung dari jam encounter agar pause, grab, & reset tidak bertabrakan dengan Animator.Update.
                animator.enabled = false;
                animator.applyRootMotion = false;
                hero.ResetPose();
                hero.stride = new ShadowStride(hero.facingRoot, hero.Spine);
                return hero;
            }

            return null;
        }

        private static void BindHeroClipsAndBones(ShadowMotionPlayback hero, Animator animator)
        {
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
            {
                switch (clip.name)
                {
                    case "Idle_Breath": hero.Rest = clip; break;
                    case "Hair_Sway": hero.hairSway = clip; break;
                    case "Search_Cover": hero.search = clip; break;
                    case "Hide_Pass": hero.hide = clip; break;
                    case "Fight_Reaction": hero.ChestHit = hero.FinalHit = clip; break;
                }
            }

            foreach (var bone in hero.GetComponentsInChildren<Transform>(true))
            {
                switch (bone.name)
                {
                    case "Spine": hero.Spine = bone; break;
                    case "UpperArm.L": hero.upperLeft = bone; break;
                    case "Forearm.L": hero.foreLeft = bone; break;
                    case "Hand.L": hero.handLeft = bone; break;
                    case "UpperArm.R": hero.upperRight = bone; break;
                    case "Forearm.R": hero.foreRight = bone; break;
                    case "Hand.R": hero.handRight = bone; break;
                }
            }

            if (hero.Rest == null || hero.search == null || hero.hide == null ||
                hero.ChestHit == null || hero.Spine == null || hero.handLeft == null || hero.handRight == null)
            {
                throw new InvalidOperationException("Raka encounter rig is missing required clips or arm bones.");
            }
        }

        private static ShadowMotionPlayback InstantiateFallbackMotionRig(Transform wrapper)
        {
            var asset = Resources.Load<GameObject>("C1ShadowMotion");
            if (asset == null)
            {
                return null;
            }

            var originals = wrapper.GetComponentsInChildren<Renderer>(true);
            var instance = Instantiate(asset, wrapper, false);
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var original in originals)
                {
                    if (renderer.name == original.name)
                    {
                        renderer.sharedMaterials = original.sharedMaterials;
                        break;
                    }
                }
            }
            foreach (var original in originals)
            {
                original.enabled = false;
            }

            var playback = instance.GetComponent<ShadowMotionPlayback>();
            playback.ResetPose();
            return playback;
        }
    }
}
