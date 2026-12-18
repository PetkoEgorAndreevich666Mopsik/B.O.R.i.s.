using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BORis
{
    // The cover outlives the menu so the first lit frame is never a hard cut.
    public sealed class WorkshopTransition : MonoBehaviour
    {
        Image cover;

        internal static void Begin(MenuAtmosphere menu, string path, System.Action cancel)
        {
            var canvas = new GameObject("Continue", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32767;
            DontDestroyOnLoad(canvas.gameObject);
            var transition = canvas.gameObject.AddComponent<WorkshopTransition>();
            transition.StartCoroutine(transition.ChangeScene(menu, path, cancel));
        }

        IEnumerator ChangeScene(MenuAtmosphere menu, string path, System.Action cancel)
        {
            cover = new GameObject("Transition", typeof(RectTransform)).AddComponent<Image>();
            var rect = cover.rectTransform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            cover.raycastTarget = false;
            cover.color = Color.clear;
            if (!menu.TryGetComponent<CanvasGroup>(out var group))
                group = menu.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            yield return Fade(menu, .36f);
            if (!menu) { Destroy(gameObject); yield break; }

            var store = new WorkshopProgressStore(path, 2);
            // The selection may have changed while fading. Never fall through to a neighbour.
            if (WorkshopProgressStore.CoastalPath != path || !store.TryLoad(out var current, out _) || current == null)
            {
                yield return Fade(menu, .32f, false);
                if (menu)
                {
                    group.interactable = true;
                    cancel();
                }
                Destroy(gameObject);
                yield break;
            }
            if (menu.Live && JsonUtility.ToJson(current) == JsonUtility.ToJson(menu.Snapshot))
                yield return menu.View.Resume(store, current);
            else
            {
                WorkshopSession.SelectMenuProfile(true, path);
                yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
            }

            // Let Start and the first layout pass settle behind a fully opaque frame.
            yield return null;
            yield return Fade(null, .46f, false);
            Destroy(gameObject);
        }

        IEnumerator Fade(MenuAtmosphere menu, float duration, bool closing = true)
        {
            for (float t = 0; t < 1; t += Mathf.Min(.04f, Time.unscaledDeltaTime) / duration)
            {
                float progress = Mathf.SmoothStep(0, 1, t);
                cover.color = new Color(0, 0, 0, closing ? progress : 1 - progress);
                if (menu) menu.FadeOut(cover.color.a);
                yield return null;
            }
            cover.color = closing ? Color.black : Color.clear;
            if (menu) menu.FadeOut(cover.color.a);
            yield return null;
        }
    }
}
