using UnityEngine;

namespace BORis
{
    public sealed class RepairConnector : MonoBehaviour
    {
        [SerializeField] Transform plug;
        [SerializeField] Vector3 disconnectOffset = new(.12f, 0f, 0f);
        [SerializeField] bool connected = true;
        [SerializeField] MeshFilter lead;
        [SerializeField] Mesh parkedLead;
        Mesh connectedLead;
        Vector3 connectedPosition;

        public bool IsConnected => connected;
        internal Transform Plug => plug;
        internal Vector3 Travel => disconnectOffset;
        internal void Click() => WorkshopAudio.Play(connected ? WorkshopSound.ConnectorOn :
            WorkshopSound.ConnectorOff, .3f, transform.position);

        void Awake()
        {
            connectedPosition = plug.localPosition;
            if (lead) connectedLead = lead.sharedMesh;
            UpdatePose();
        }

        internal void SetConnected(bool value)
        {
            connected = value;
            UpdatePose();
        }

        void UpdatePose()
        {
            plug.localPosition = connectedPosition + (connected ? Vector3.zero : disconnectOffset);
            if (lead && parkedLead) lead.sharedMesh = connected ? connectedLead : parkedLead;
        }
    }
}
