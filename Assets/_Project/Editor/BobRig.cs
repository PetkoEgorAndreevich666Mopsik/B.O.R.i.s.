using BORis;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// The fitting room can resolve the source model directly, without loading an order.
internal sealed class BobRig : BobServiceRig
{
    public BobRig(Scene scene) : base(scene,
        AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/BobFit.fbx")) {}
}
