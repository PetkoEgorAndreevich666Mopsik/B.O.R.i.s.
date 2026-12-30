using UnityEngine;

namespace BORis
{
    public sealed partial class MasterPresence
    {
        // One history per hand, sampled before the render-only framing pass.
        // A brush reversal and a turn of the driver both move the cuff, even
        // when the tip is planted. A stationary tool generates no motion.
        struct ArmDynamics
        {
            RepairTool previous;
            Vector3 lastCuff, drive, elbow, shoulder;

            // Lean into a distant panel before solving the two links. Let
            // the shoulder take up excess height and depth, never the width
            // of the sweep. Otherwise the entire pass hits the reach limit
            // and the elbow stays straight even in front of the shoulder.
            public static Vector3 BrushReach(Vector3 line)
            {
                const float comfortable = .50f, reserve = .065f;
                float distance = Mathf.Sqrt(line.y*line.y + line.z*line.z);
                float excess = distance-comfortable;
                if (excess <= 0) return line;
                // Unit slope at the transition, easing towards a 565 mm span.
                float scale = (comfortable + reserve*excess/(reserve+excess))/distance;
                return new Vector3(line.x,line.y*scale,line.z*scale);
            }

            public void Apply(RepairTool tool, Vector3 cuff, float travel, float dt,
                ref Vector3 fore, ref Vector3 inward, ref float flex)
            {
                var delta = cuff - lastCuff;
                lastCuff = cuff;
                if (!tool || tool != previous || travel <= 0 || dt > .12f)
                {
                    previous = tool;
                    drive = elbow = shoulder = Vector3.zero;
                    return;
                }

                if (dt > 0)
                {
                    // Filter time and lag (seconds), maximum input offset
                    // (metres). Cap the input before integration so
                    // a sudden change of aim cannot store a large impulse.
                    (float response, float lag, float limit) = tool switch
                    {
                        WeldingTool     => (.022f, .046f, .017f),
                        BrushTool       => (.016f, .036f, .014f),
                        ScrewdriverTool => (.014f, .030f, .011f),
                        SolderingTool   => (.012f, .022f, .009f),
                        TweezersTool    => (.010f, .015f, .006f),
                        _ => (.015f, 0f, 0f)
                    };
                    var target = Vector3.ClampMagnitude(delta*(lag/dt),limit);

                    // Exact step of three cascaded first-order filters with
                    // constant input over this frame. Update downstream first
                    // so every stage uses the same previous sample.
                    float t = dt/response;
                    float decay = Mathf.Exp(-t);
                    var change = (drive-target)*t;
                    shoulder = target + (shoulder-target + (elbow-target + .5f*change)*t)*decay;
                    elbow = target + (elbow-target + change)*decay;
                    drive = target + (drive-target)*decay;
                }

                // Brake with one small follow-through. Fade before seating
                // so the socket and the resting hand retain their exact pose.
                float load = Ease(.03f,.36f,travel);
                var brake = elbow-shoulder;
                var lower = (elbow + .85f*brake)*load;
                var upper = (elbow + .50f*brake)*load;
                if (lower.sqrMagnitude + upper.sqrMagnitude < 1e-10f) return;

                // Tilt the bend plane slightly behind the forearm. Motion
                // towards the body folds the hinge instead of shortening a
                // bone. Bend still applies wrist and joint limits afterwards.
                var tilt = Vector3.Cross(upper,fore)/MasterGlove.Forearm;
                inward += Vector3.Cross(tilt,inward);
                flex += Vector3.Dot(upper,fore)*Mathf.Rad2Deg/MasterGlove.UpperArm;
                fore = (fore - lower/MasterGlove.Forearm).normalized;
            }
        }
    }
}
