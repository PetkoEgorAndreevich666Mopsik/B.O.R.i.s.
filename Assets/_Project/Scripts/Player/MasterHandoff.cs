#if UNITY_EDITOR
using UnityEngine;

namespace BORis
{
    // The one-arm trial has an orthographic camera and no Player prefab.
    // Keep its finger sensors and the grip physics independent of this hand.
    internal sealed class MasterHandoff : MonoBehaviour
    {
        MasterWardrobe wardrobe;
        MasterGlove glove;
        Transform card;
        System.Func<bool> holding;
        float reach;
        Vector3 edge;
        Quaternion angle;

        internal void Bind(Transform frame, System.Func<bool> hasWeight)
        {
            card = frame;
            holding = hasWeight;
            wardrobe = new MasterWardrobe();
            glove = new MasterGlove(transform,true,wardrobe,widePinch:true);
            glove.Root.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!card) return;
            bool held = holding();
            reach = Mathf.MoveTowards(reach,held ? 1 : 0,Time.deltaTime*(held ? 7 : 3.4f));
            if (glove.Root.gameObject.activeSelf != (reach > 0)) glove.Root.gameObject.SetActive(reach > 0);
            if (reach <= 0) return;
            if (held)
            {
                edge = card.TransformPoint(.158f,-.217f,-.003f);
                angle = card.rotation * Quaternion.LookRotation(new Vector3(-1,.16f,.02f),Vector3.forward);
            }
            float t = Mathf.SmoothStep(0,1,reach);
            float pinch = .3f+.7f*t*t;
            Quaternion pose = angle*Quaternion.Euler(0,0,(1-t)*-24);
            Vector3 point = edge + (1-t)*new Vector3(.79f,-.06f,-.13f);
            Vector3 wrist = point - pose*glove.GripPoint(.27f,pinch);
            glove.Root.SetPositionAndRotation(wrist,pose);
            glove.Pose(.27f,pinch);
            glove.Sleeve(wrist+new Vector3(.68f,.005f,-.30f));
        }

        void OnDestroy()
        {
            glove?.Dispose();
            wardrobe?.Dispose();
        }
    }
}
#endif
