using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using VRC.SDK3.Avatars.Components;

namespace AvatarAutoThumbnailer.EditorTools
{
    /// <summary>
    /// 撮影用のポーズを付ける。アバターごとに体格が違うので、腕の位置は頭や腰の位置から計算する
    /// </summary>
    static class AutoThumbnailerPose
    {
        const string SdkAnimationFolder = "Packages/com.vrchat.avatars/Samples/AV3 Demo Assets/Animation/";
        const string StandClipPath = SdkAnimationFolder + "ProxyAnim/proxy_stand_still.anim";
        const string LocomotionPath = SdkAnimationFolder + "Controllers/vrc_AvatarV3LocomotionLayer.controller";

        static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Little" };

        enum HandShape
        {
            Relax,
            Open,
            Peace,
            Fist,
        }

        public static void Apply(GameObject avatar, Animator animator, AutoThumbnailer settings)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if (settings.pose == PosePreset.Idle)
            {
                PlayIdle(avatar, animator);
                return;
            }

            if (settings.pose == PosePreset.Custom)
            {
                if (!settings.poseClip) throw new Exception("撮影に使うアニメーションを選んでください。");

                PlayClip(animator, settings.poseClip, settings.poseTime * settings.poseClip.length);
                return;
            }

            var standClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(StandClipPath);
            if (standClip) PlayClip(animator, standClip, 0);
            else PlayIdle(avatar, animator);

            SetHandsAndHead(animator, settings.pose);
            SetArms(avatar, animator, settings.pose);
        }

        static void SetHandsAndHead(Animator animator, PosePreset pose)
        {
            switch (pose)
            {
                case PosePreset.Peace:
                    SetMuscles(animator, HandShape.Peace, HandShape.Relax, 0.25f);
                    break;
                case PosePreset.DoublePeace:
                    SetMuscles(animator, HandShape.Peace, HandShape.Peace, 0);
                    break;
                case PosePreset.Wave:
                    SetMuscles(animator, HandShape.Open, HandShape.Relax, 0.2f);
                    break;
                case PosePreset.Cheeks:
                    SetMuscles(animator, HandShape.Open, HandShape.Open, 0.2f);
                    break;
                case PosePreset.Hips:
                    SetMuscles(animator, HandShape.Fist, HandShape.Fist, 0);
                    break;
                default:
                    SetMuscles(animator, HandShape.Relax, HandShape.Relax, 0);
                    break;
            }
        }

        static void SetArms(GameObject avatar, Animator animator, PosePreset pose)
        {
            var head = animator.GetBoneTransform(HumanBodyBones.Head).position;
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
            var eye = avatar.transform.TransformPoint(avatar.GetComponent<VRCAvatarDescriptor>().ViewPosition);

            // 首の付け根から目までの高さを、顔の大きさの目安にする
            var face = Mathf.Clamp(eye.y - head.y, head.y * 0.03f, head.y * 0.12f);
            var faceFront = Mathf.Max(eye.z, head.z + face * 0.8f);
            var torso = head.y - hips.y;

            foreach (var right in new[] { true, false })
            {
                var side = right ? 1f : -1f;

                // xは体の外側がプラス
                Vector3 FromHead(float x, float y, float z) => new Vector3(head.x + side * x * face, head.y + y * face, z);
                Vector3 Direction(float x, float y, float z) => new Vector3(side * x, y, z).normalized;

                switch (pose)
                {
                    case PosePreset.Peace when right:
                    case PosePreset.DoublePeace:
                        MoveArm(animator, right,
                            hand: FromHead(2.1f, -0.35f, faceFront + face * 0.3f),
                            elbow: Direction(0.7f, -1, -0.1f),
                            fingers: Direction(0.15f, 1, 0.1f),
                            palm: Vector3.forward);
                        SpreadPeaceFingers(animator, right, 13);
                        break;

                    case PosePreset.Wave when right:
                        MoveArm(animator, right,
                            hand: FromHead(3f, 0.1f, faceFront - face * 0.2f),
                            elbow: Direction(0.7f, -1, -0.1f),
                            fingers: Direction(0.25f, 1, 0),
                            palm: Vector3.forward);
                        break;

                    case PosePreset.Cheeks:
                        MoveArm(animator, right,
                            hand: FromHead(1.2f, -1f, faceFront + face * 0.55f),
                            elbow: Direction(0.8f, -1, 0.1f),
                            fingers: Direction(0.12f, 1, -0.15f),
                            palm: Direction(-1, 0, -0.35f));
                        break;

                    case PosePreset.Hips:
                        var thigh = animator.GetBoneTransform(right ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg).position;
                        var waist = Mathf.Abs(thigh.x - hips.x) * 2.1f;
                        MoveArm(animator, right,
                            hand: new Vector3(hips.x + side * waist, hips.y + torso * 0.16f, hips.z + face * 0.2f),
                            elbow: Direction(1, 0.1f, -0.35f),
                            fingers: Direction(-0.8f, -0.5f, 0.3f),
                            palm: Direction(-0.2f, -0.6f, -1));
                        break;

                    case PosePreset.Behind:
                        MoveArm(animator, right,
                            hand: new Vector3(hips.x + side * face * 0.5f, hips.y + torso * 0.05f, hips.z - face * 2.4f),
                            elbow: Direction(1, 0, -0.5f),
                            fingers: Direction(-0.7f, -0.7f, 0),
                            palm: Vector3.back);
                        break;
                }
            }
        }

        static void PlayClip(Animator animator, AnimationClip clip, float time)
        {
            animator.runtimeAnimatorController = null;
            animator.Rebind();

            var graph = PlayableGraph.Create("AutoThumbnailer");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            AnimationPlayableOutput.Create(graph, "Pose", animator).SetSourcePlayable(playable);

            // 1回だけだと前の時刻からの移動として扱われるので、2回呼んで確定させる
            playable.SetTime(time);
            playable.SetTime(time);
            graph.Evaluate(0);
            graph.Destroy();
        }

        static void PlayIdle(GameObject avatar, Animator animator)
        {
            var layers = avatar.GetComponent<VRCAvatarDescriptor>().baseAnimationLayers;
            var baseLayer = layers.FirstOrDefault(l => l.type == VRCAvatarDescriptor.AnimLayerType.Base);

            var controller = baseLayer.isDefault ? null : baseLayer.animatorController;
            if (!controller) controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(LocomotionPath);
            if (!controller) return;

            animator.runtimeAnimatorController = controller;
            animator.Rebind();

            foreach (var parameter in animator.parameters)
            {
                if (parameter.name != "Grounded" && parameter.name != "Upright") continue;

                if (parameter.type == AnimatorControllerParameterType.Float) animator.SetFloat(parameter.name, 1);
                if (parameter.type == AnimatorControllerParameterType.Bool) animator.SetBool(parameter.name, true);
            }

            // 立ちポーズに落ち着くまで進める
            for (var i = 0; i < 20; i++)
            {
                animator.Update(0.1f);
            }
        }

        static void SetMuscles(Animator animator, HandShape rightHand, HandShape leftHand, float headTilt)
        {
            using (var handler = new HumanPoseHandler(animator.avatar, animator.transform))
            {
                var pose = new HumanPose();
                handler.GetHumanPose(ref pose);

                for (var i = 0; i < HumanTrait.MuscleCount; i++)
                {
                    var muscle = HumanTrait.MuscleName[i];
                    if (muscle == "Head Tilt Left-Right")
                    {
                        pose.muscles[i] = headTilt;
                        continue;
                    }

                    var isRight = muscle.StartsWith("Right ");
                    var isLeft = muscle.StartsWith("Left ");
                    var finger = FingerNames.FirstOrDefault(muscle.Contains);
                    if ((!isRight && !isLeft) || finger == null) continue;

                    pose.muscles[i] = muscle.EndsWith("Spread") ? 0 : GetFingerStretch(isRight ? rightHand : leftHand, finger);
                }

                var position = animator.transform.position;
                var rotation = animator.transform.rotation;
                handler.SetHumanPose(ref pose);
                animator.transform.SetPositionAndRotation(position, rotation);
            }
        }

        static float GetFingerStretch(HandShape shape, string finger)
        {
            const float straight = 0.75f;
            const float relaxed = 0.15f;
            var bent = finger == "Thumb" ? -0.6f : -0.8f;

            switch (shape)
            {
                case HandShape.Open: return straight;
                case HandShape.Relax: return relaxed;
                case HandShape.Peace: return finger == "Index" || finger == "Middle" ? straight : bent;
                default: return bent;
            }
        }

        // Spreadのマッスルだけだとピースがほとんど開かないアバターがあるので、指の骨を直接回す
        static void SpreadPeaceFingers(Animator animator, bool right, float degrees)
        {
            var index = GetBone(animator, right, HumanBodyBones.RightIndexProximal, HumanBodyBones.LeftIndexProximal);
            var indexNext = GetBone(animator, right, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.LeftIndexIntermediate);
            var middle = GetBone(animator, right, HumanBodyBones.RightMiddleProximal, HumanBodyBones.LeftMiddleProximal);
            var middleNext = GetBone(animator, right, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.LeftMiddleIntermediate);
            if (!index || !indexNext || !middle || !middleNext) return;

            var indexDirection = (indexNext.position - index.position).normalized;
            var middleDirection = (middleNext.position - middle.position).normalized;
            var center = (indexDirection + middleDirection).normalized;
            var axis = Vector3.Cross(center, index.position - middle.position).normalized;

            RotateToward(index, indexNext.position, Quaternion.AngleAxis(degrees, axis) * center);
            RotateToward(middle, middleNext.position, Quaternion.AngleAxis(-degrees, axis) * center);
        }

        static void MoveArm(Animator animator, bool right, Vector3 hand, Vector3 elbow, Vector3 fingers, Vector3 palm)
        {
            var upperArm = GetBone(animator, right, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftUpperArm);
            var lowerArm = GetBone(animator, right, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftLowerArm);
            var handBone = GetBone(animator, right, HumanBodyBones.RightHand, HumanBodyBones.LeftHand);
            if (!upperArm || !lowerArm || !handBone) return;

            BendArm(upperArm, lowerArm, handBone, hand, elbow);
            TurnHand(animator, right, lowerArm, handBone, fingers, palm);
        }

        // 2ボーンIK。elbowは肘を向けたい方向
        static void BendArm(Transform upperArm, Transform lowerArm, Transform hand, Vector3 target, Vector3 elbow)
        {
            var upperLength = Vector3.Distance(upperArm.position, lowerArm.position);
            var lowerLength = Vector3.Distance(lowerArm.position, hand.position);

            var toTarget = target - upperArm.position;
            var direction = toTarget.normalized;
            var distance = Mathf.Clamp(toTarget.magnitude,
                Mathf.Abs(upperLength - lowerLength) + 0.001f,
                (upperLength + lowerLength) * 0.995f);

            var along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2 * distance);
            var outward = Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - along * along));
            var elbowDirection = Vector3.ProjectOnPlane(elbow, direction).normalized;

            var elbowPosition = upperArm.position + direction * along + elbowDirection * outward;
            var handPosition = upperArm.position + direction * distance;

            RotateToward(upperArm, lowerArm.position, elbowPosition - upperArm.position);
            RotateToward(lowerArm, hand.position, handPosition - lowerArm.position);
        }

        static void TurnHand(Animator animator, bool right, Transform lowerArm, Transform hand, Vector3 fingers, Vector3 palm)
        {
            var index = GetBone(animator, right, HumanBodyBones.RightIndexProximal, HumanBodyBones.LeftIndexProximal);
            var middle = GetBone(animator, right, HumanBodyBones.RightMiddleProximal, HumanBodyBones.LeftMiddleProximal);
            var little = GetBone(animator, right, HumanBodyBones.RightLittleProximal, HumanBodyBones.LeftLittleProximal);
            if (!middle) middle = index;
            if (!index || !little) return;

            // 骨の軸の向きはアバターによって違うので、指の付け根の位置から手の向きを出す
            Quaternion GetHandRotation()
            {
                var forward = middle.position - hand.position;
                var palmDirection = Vector3.Cross(forward, index.position - little.position);
                return Quaternion.LookRotation(forward, right ? -palmDirection : palmDirection);
            }

            var target = Quaternion.LookRotation(fingers, palm);

            // 手首だけで回すと細くねじれて見えるので、ひねりの半分は前腕で回す
            var turn = target * Quaternion.Inverse(GetHandRotation());
            var twist = GetTwist(turn, (hand.position - lowerArm.position).normalized);
            lowerArm.rotation = Quaternion.Slerp(Quaternion.identity, twist, 0.5f) * lowerArm.rotation;

            hand.rotation = target * Quaternion.Inverse(GetHandRotation()) * hand.rotation;
        }

        static Quaternion GetTwist(Quaternion rotation, Vector3 axis)
        {
            var projected = Vector3.Project(new Vector3(rotation.x, rotation.y, rotation.z), axis);
            var twist = new Quaternion(projected.x, projected.y, projected.z, rotation.w);

            return Quaternion.Dot(twist, twist) > 1e-6f ? twist.normalized : Quaternion.identity;
        }

        static void RotateToward(Transform bone, Vector3 childPosition, Vector3 direction)
        {
            bone.rotation = Quaternion.FromToRotation(childPosition - bone.position, direction) * bone.rotation;
        }

        static Transform GetBone(Animator animator, bool right, HumanBodyBones rightBone, HumanBodyBones leftBone)
        {
            return animator.GetBoneTransform(right ? rightBone : leftBone);
        }
    }
}
