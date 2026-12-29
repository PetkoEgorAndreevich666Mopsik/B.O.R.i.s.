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

        // Workbench has already advanced the real eye for targeting. Only
        // the small, depth-compensated sideways lean is render-only.
        void ShiftEye(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view || shifted) return;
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
            if (!shifted || camera != view) return;
            shifted = false;
            if (!camera) return;
            camera.transform.localPosition = savedEye;
            camera.ResetProjectionMatrix();
        }
    }
}
