using System.Collections;
using UnityEngine;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        BoxCollider photoMount;
        internal bool CarryingPhoto { get; private set; }
        static readonly Vector3 InsideLid = new(.097f, -.011f, -.215f);
        static readonly Vector3 InFrame = new(0, .007f, 0);
        static readonly Quaternion OnLid = Quaternion.Euler(180, -4, 0);

        void BuildPhotoMount()
        {
            var patch = Group("Faded photograph mark", transform, Vector3.zero);
            var bay = session.Window.transform;
            patch.SetPositionAndRotation(bay.TransformPoint(-2.77f, 1.97f, .01f),
                Quaternion.LookRotation(Vector3.up, bay.forward));
            Box(patch, Vector3.zero, new Vector3(.238f, .002f, .193f), Paint(0x938677));
            Box(patch, Vector3.up * .001f, new Vector3(.224f, .002f, .187f), Paint(0xB8AC95));
            var alloy = Paint(0x785B40);
            var slot = Paint(0x3F362A);
            foreach (int side in new[] { -1, 1 })
            {
                Disc(patch, new(side * .101f, .008f, .084f), .014f, .013f, alloy);
                var groove = Shape(patch, new(side * .101f, .0148f, .084f), new(.010f, .001f, .002f), slot, "Cube");
                groove.localRotation = Quaternion.Euler(0, 33 * side, 0);
            }
            photoMount = patch.gameObject.AddComponent<BoxCollider>();
            photoMount.center = new Vector3(0, .012f, 0);
            photoMount.size = new Vector3(.27f, .027f, .23f);
        }

        // Only the last stable location is saved. Walking with the print never consumes it.
        void RestorePhoto()
        {
            CarryingPhoto = false;
            var photo = photoHit.transform;
            photo.SetParent(state.photoHanging ? photoMount.transform : lid, false);
            photo.SetLocalPositionAndRotation(state.photoHanging ? InFrame : InsideLid,
                state.photoHanging ? Quaternion.identity : OnLid);
            photo.gameObject.SetActive(true);
            photoHit.enabled = !state.photoHanging;
        }

        Pose HandPhoto()
        {
            var view = player.View;
            float depth = Mathf.Max(view.nearClipPlane + .08f, .28f / Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f));
            return new Pose(view.ViewportToWorldPoint(new Vector3(.76f, .18f, depth)),
                view.transform.rotation * Quaternion.Euler(-73, 8, -12));
        }

        void FollowPhoto()
        {
            var hand = HandPhoto();
            var photo = photoHit.transform;
            float t = 1 - Mathf.Exp(-Time.deltaTime * 26);
            photo.SetPositionAndRotation(Vector3.Lerp(photo.position, hand.position, t), Quaternion.Slerp(photo.rotation, hand.rotation, t));
        }

        IEnumerator LiftPhoto()
        {
            handling = true;
            photoHit.enabled = false;
            var photo = photoHit.transform;
            photo.SetParent(transform, true);
            inFingers = photo;
            var hand = HandPhoto();
            WorkshopAudio.Play(WorkshopSound.PaperLift, .18f, photo.position);
            yield return MoveProp(photo, hand.position, hand.rotation, .32f, .06f);
            CarryingPhoto = true;
            inFingers = null;
            handling = false;
            changedFrame = Time.frameCount;
        }

        IEnumerator PlacePhoto(bool hang)
        {
            handling = true;
            var destination = hang ? photoMount.transform : lid;
            var target = destination.TransformPoint(hang ? InFrame : InsideLid);
            var rotation = hang ? destination.rotation : destination.rotation * OnLid;
            var photo = photoHit.transform;
            Vector3 clear = rotation * Vector3.up;
            yield return MoveProp(photo, target + clear * .055f + Vector3.up * .012f, rotation, .34f, .07f);
            yield return MoveProp(photo, target, rotation, .13f, 0);
            state.photoHanging = hang;
            RestorePhoto();
            WorkshopAudio.Play(WorkshopSound.StickerPress, .13f, target);
            Save();
            handling = false;
            changedFrame = Time.frameCount;
        }

        internal void CancelPhoto()
        {
            RestorePhoto();
            changedFrame = Time.frameCount;
            WorkshopAudio.Play(WorkshopSound.PaperLift, .09f);
        }
    }
}
