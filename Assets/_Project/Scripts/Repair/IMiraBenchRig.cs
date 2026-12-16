using System;
using UnityEngine;

namespace BORis
{
    // The fit study supplies the model in the Editor. Gameplay only needs its moving parts.
    public interface IMiraBenchRig : IDisposable
    {
        Transform Root { get; }
        Transform Node(string key);
        void SetPlug(bool left, float travel);
        void SetLid(float travel);
        void SetArms(float left, float right);
    }
}
