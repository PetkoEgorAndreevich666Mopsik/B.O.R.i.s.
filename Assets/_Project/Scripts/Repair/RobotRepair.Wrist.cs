using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class RobotRepair
    {
        MeshFilter probeArm;
        Mesh wholeArm, beam, gripper;
        Transform probeWrist;

        void PrepareProbeWrist()
        {
            if (probeWrist == null)
            {
                var arm = shoulder.Find("Arm");
                var model = arm != null ? arm.Find("ArmModel/BlenderMesh") : null;
                if (model == null || !model.TryGetComponent(out probeArm)) return;
                wholeArm = probeArm.sharedMesh;
                if (wholeArm == null || !wholeArm.isReadable) return;

                // refine_robot.py joins the beam, bearing and jaws in one FBX mesh.
                // Keep the original vertices, normals and materials. Only the triangle
                // lists differ, and only this robot uses them during a successful probe.
                var vertices = wholeArm.vertices;
                beam = Instantiate(wholeArm);
                gripper = Instantiate(wholeArm);
                var fixedFaces = new List<int>();
                var rollingFaces = new List<int>();
                for (int part = 0; part < wholeArm.subMeshCount; part++)
                {
                    fixedFaces.Clear();
                    rollingFaces.Clear();
                    int[] indices = wholeArm.GetTriangles(part);
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        // The collar ends at .5675 and the actuator starts at .57.
                        // Its inspection cap overhangs that gap on the front face.
                        Vector3 v = vertices[indices[i]];
                        bool rolls = v.x > .568f || v.x > .52f && v.z < -.39f;
                        var faces = rolls ? rollingFaces : fixedFaces;
                        faces.Add(indices[i]);
                        faces.Add(indices[i + 1]);
                        faces.Add(indices[i + 2]);
                    }
                    beam.SetTriangles(fixedFaces, part);
                    gripper.SetTriangles(rollingFaces, part);
                }
                beam.UploadMeshData(true);
                gripper.UploadMeshData(true);

                // The X axis of Arm runs through the bearing. Rotate in the shoulder
                // frame, outside the non-uniform scale of Arm, to keep both jaws rigid.
                probeWrist = new GameObject("ProbeWrist").transform;
                probeWrist.gameObject.layer = model.gameObject.layer;
                probeWrist.SetParent(shoulder, false);
                probeWrist.localPosition = arm.localPosition;
                probeWrist.localScale = arm.localScale;
                probeWrist.gameObject.AddComponent<MeshFilter>().sharedMesh = gripper;
                probeWrist.gameObject.AddComponent<MeshRenderer>().sharedMaterials =
                    model.GetComponent<MeshRenderer>().sharedMaterials;
            }
            probeArm.sharedMesh = beam;
            probeWrist.gameObject.SetActive(true);
        }

        void ResetProbeWrist()
        {
            if (probeWrist == null) return;
            probeWrist.localRotation = Quaternion.identity;
            probeWrist.gameObject.SetActive(false);
            if (probeArm != null) probeArm.sharedMesh = wholeArm;
        }

        void OnDestroy()
        {
            if (beam != null) Destroy(beam);
            if (gripper != null) Destroy(gripper);
        }
    }
}
