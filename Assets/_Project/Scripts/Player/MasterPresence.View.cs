using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    public sealed partial class MasterPresence
    {
        Vector2 headShift, headVelocity;
        float workDepth;
        Vector3 eyePosition, savedEye;
        bool shifted;
        int transitCount, hiddenCount;
        Vector3? savedLeft, savedRight;
        Vector3 leftOffset, rightOffset;

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += ShiftEye;
            RenderPipelineManager.endCameraRendering += RestoreEye;
        }

        void StopFollowingChest()
        {
            RenderPipelineManager.beginCameraRendering -= ShiftEye;
            RenderPipelineManager.endCameraRendering -= RestoreEye;
            RestoreEye(default,view);
            ResetLean();
        }

        void ResetLean()
        {
            headShift = headVelocity = Vector2.zero;
            workDepth = 0;
        }

        void FollowChest(float lateral, float brace, Vector3? contact)
        {
            if (Time.deltaTime <= 0) return;
            float strength = GameplaySettings.BenchMotion * .01f;
            if (strength <= 0)
            {
                ResetLean();
                return;
            }
            // Keep focus on the seam even if the nozzle is lifted across a gap.
            Vector3? point = held switch
            {
                WeldingTool torch when torch.Target => torch.Target.Point(.5f),
                SolderingTool iron when iron.Target => iron.Target.PointOnSeam(.5f),
                _ => held ? held.WorkPoint : contact
            };
            bool aiming = point.HasValue && !interaction.ReadingJournal;
            if (aiming)
            {
                var eye = view.transform;
                float depth = Vector3.Dot(point.Value-eye.position,eye.forward);
                if (depth > view.nearClipPlane) workDepth = depth;
            }
            // The head trails the shoulders. Ease off on the return instead of
            // following the wrist back across the bench to the empty socket.
            var goal = Vector2.zero;
            if ((aiming || brace >= .999f) && !interaction.IsViewMoving)
                goal = new Vector2(.19f*lateral,.016f*weight.y+.019f*brace) * strength;
            MoveEye(goal,Time.deltaTime,.112f);
        }

        void ReleaseView(float dt)
        {
            if (!player.IsReturning) ResetLean();
            else MoveEye(Vector2.zero,dt,.075f);
        }

        void MoveEye(Vector2 goal, float dt, float damping)
        {
            if (workDepth <= 0 || dt <= 0) return;
            eyePosition = view.transform.localPosition;
            // Bound angular travel as well as distance for close inspection.
            float limit = Mathf.Min(.064f,.044f*workDepth);
            headShift = Vector2.SmoothDamp(headShift,Vector2.ClampMagnitude(goal,limit),
                ref headVelocity,damping,.5f,dt);
            headShift = Vector2.ClampMagnitude(headShift,limit);
            if (goal == Vector2.zero && headShift.sqrMagnitude < 1e-9f) ResetLean();
        }

        // Offset of a camera-facing plane, for overlays rendered into a
        // texture. The plane through the point of contact stays put.
        public Vector3 BenchViewOffset(float depth)
        {
            if (!view || workDepth <= 0 || view.orthographic || view.stereoEnabled
                || view.transform.localPosition != eyePosition) return Vector3.zero;
            return view.transform.TransformDirection(headShift.x,headShift.y,0)*(1-depth/workDepth);
        }

        // A wide overhead shot can put even the nearest frame edge more
        // than a full arm away. Move the rigid assembly towards the lens
        // along the tip ray. This preserves the tip's pixel, both link
        // lengths and the grip without touching a collider or the real tool.
        void FrameArm(MasterGlove glove, WorkMotion arm, ref Vector3? saved, ref Vector3 offset)
        {
            if (!arm.ready || view.orthographic || view.stereoEnabled) return;
            if (!arm.tool && !arm.reaching && arm.phase >= 1 && arm.assist.amount <= 0) return;
            var t = view.transform;
            var shoulder = t.InverseTransformPoint(glove.SleeveOrigin)
                + arm.forearmAxis*MasterGlove.Forearm + arm.upperAxis*MasterGlove.UpperArm;
            float slope = Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad);
            var rim = new Vector3(0,1,slope).normalized;
            float beyond = Vector3.Dot(shoulder,rim)+.054f;
            bool precision = arm.tool is TweezersTool && arm.transfer.travel > 0;
            if (beyond <= 0 && !precision) return;
            // During an empty reach leave the stand and its contents in
            // place. Once lifted, carry only this arm's copy with the hand.
            float carrying = arm.tool ? Ease(0,.30f,arm.transfer.travel) : 0;
            Vector3 at = arm.tool ? arm.tool.Dock.position+arm.tool.Dock.rotation*GripCentre(arm.tool) : arm.tip;
            var pivot = Vector3.Lerp(at,arm.tip,carrying);
            // A hand can start on the drive after unplugging it. Projecting
            // that empty palm along the distant dock ray throws it across the
            // board. Follow the palm until the fingers curl around the grip.
            if (arm.tool && arm.transfer.travel == 0 && arm.transfer.approach < .72f)
            {
                var palm = glove.Root.TransformPoint(glove.GripPoint(arm.grip,arm.pinch));
                pivot = Vector3.Lerp(palm,at,Ease(MasterGlove.FirstCurl,.72f,arm.transfer.approach));
            }
            var ray = t.InverseTransformPoint(pivot)-t.InverseTransformVector(BenchViewOffset(0));
            float distance = Vector3.Dot(ray,rim);
            float fraction = distance > .1f ? beyond/distance : 0;
            if (precision && ray.z > view.nearClipPlane)
            {
                // Plan the lift from the cradle, before the shoulder would
                // cross the rim. Keep a common projected size for hovering,
                // pinching and pulling, with the same tip under the pointer.
                float lift = Ease(0,.97f,arm.transfer.travel);
                float depth = Mathf.Lerp(t.InverseTransformPoint(at).z,.70f/slope,lift);
                fraction = Mathf.Max(fraction,1-depth/ray.z);
            }
            if (fraction <= 0) return;
            fraction = Mathf.Min(fraction,.65f);
            offset = t.TransformVector(-ray*fraction);
            saved = glove.Root.localPosition;
            glove.Root.position += offset;
            if (!arm.tool || carrying <= 0) return;
            if (arm.firstPart == arm.endPart)
            {
                var tool = arm.tool.transform;
                CarryTool(arm.tool,new Pose(tool.position+offset,tool.rotation));
            }
            else
                for (int i=arm.firstPart;i<arm.endPart;i++)
                    travellingParts[i].renderer.transform.position += offset;
        }

        void UnframeArm(MasterGlove glove, WorkMotion arm, ref Vector3? saved, Vector3 offset)
        {
            if (!saved.HasValue) return;
            glove.Root.localPosition = saved.Value;
            if (arm.tool && arm.transfer.travel > 0)
                for (int i=arm.firstPart;i<arm.endPart;i++)
                    travellingParts[i].renderer.transform.position -= offset;
            saved = null;
        }

        // Workbench has already advanced the real eye for targeting. Only
        // the small, depth-compensated sideways lean is render-only.
        void ShiftEye(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view || shifted || savedLeft.HasValue || savedRight.HasValue
                || !working || !working.gameObject.activeSelf) return;
            transitCount = displayed;
            hiddenCount = concealed.Count;
            FrameArm(workLeft,leftMotion,ref savedLeft,ref leftOffset);
            FrameArm(workRight,rightMotion,ref savedRight,ref rightOffset);
            var translation = BenchViewOffset(0);
            if (translation == Vector3.zero) return;
            var t = camera.transform;
            savedEye = t.localPosition;
            var projection = camera.projectionMatrix;
            // Off-axis perspective cancels eye translation at the working
            // depth. The forearms and workshop still move by parallax.
            projection.m02 -= projection.m00 * headShift.x / workDepth;
            projection.m12 -= projection.m11 * headShift.y / workDepth;
            t.position += translation;
            camera.projectionMatrix = projection;
            shifted = true;
        }

        void RestoreEye(ScriptableRenderContext context, Camera camera)
        {
            if (camera && camera != view) return;
            if (savedLeft.HasValue || savedRight.HasValue)
            {
                UnframeArm(workLeft,leftMotion,ref savedLeft,leftOffset);
                UnframeArm(workRight,rightMotion,ref savedRight,rightOffset);
                RestoreTool(transitCount,hiddenCount);
            }
            if (!shifted || camera != view) return;
            shifted = false;
            if (!camera) return;
            camera.transform.localPosition = savedEye;
            camera.ResetProjectionMatrix();
        }
    }
}
