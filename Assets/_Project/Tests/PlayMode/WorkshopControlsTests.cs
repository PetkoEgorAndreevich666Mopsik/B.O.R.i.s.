using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class WorkshopControlsTests
{
    readonly InputTestFixture input = new();
    Keyboard keyboard;
    CharacterController body;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        input.Setup();
        keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/WorkshopPrototype.unity");
        body = Object.FindAnyObjectByType<PlayerController>().GetComponent<CharacterController>();
    }

    [UnityTest]
    public IEnumerator BorisSubtitlesKeepEveryWordAcrossCanvasScales()
    {
        var context = body.GetComponentInChildren<ContextHintView>(true);
        var label = context.GetComponentInChildren<UnityEngine.UI.Text>(true);
        var canvas = label.canvas.rootCanvas;
        var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
        float original = canvas.scaleFactor;
        scaler.enabled = false;
        try
        {
            foreach (var scale in new[] { .625f, .8f, 1f, 1.5f, 2f })
            foreach (var text in new[] { "Борис · Связь восстановлена.", "Борис · Мастер?.. Это вы?",
                         "Борис · Приделайте мне ноги, пожалуйста.", "Борис · Ну что, напарник… позовём первого клиента?",
                         "Мастер · Оставайся.", "Борис · Помню, как мы бегали к последнему парому.",
                         "Мира · Теперь и обнять можно, и помахать рукой!",
                         "Мира · Рука не начинает движение, хотя привод недавно заменили. Проверьте, почему питание не доходит до мотора." })
            {
                canvas.scaleFactor = scale;
                context.PresentSpeech(text);
                Canvas.ForceUpdateCanvases();
                MainMenuFlowTests.AssertDialogue(label, text);
                var dialogue = canvas.transform.Find("Dialogue");
                foreach (var part in dialogue.GetComponentsInChildren<UnityEngine.UI.Text>())
                {
                    if (part.text.Length == 0) continue;
                    Assert.That(part.preferredHeight, Is.LessThanOrEqualTo(part.rectTransform.rect.height), text);
                    var rt = part.rectTransform;
                    Assert.That(Mathf.Abs(rt.anchoredPosition.x) + part.preferredWidth * rt.localScale.x / 2,
                        Is.LessThan(((RectTransform)dialogue).rect.width / 2), text);
                }
            }
        }
        finally
        {
            context.Hide();
            canvas.scaleFactor = original;
            scaler.enabled = true;
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator BalconyDoorStartsClosedAndMutesStreetSoundOnlyInside()
    {
        var door = GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>();
        var ambience = Object.FindAnyObjectByType<WorkshopAmbience>().transform;
        var wind = ambience.Find("BalconyWind").GetComponent<AudioSource>();
        var traffic = ambience.Find("DistantTraffic").GetComponent<AudioSource>();

        PlacePlayer(4.15f, 1.2f, Vector3.right);
        yield return null;
        Assert.That(door.OpenFraction, Is.Zero);
        Assert.That(wind.volume, Is.Zero);
        Assert.That(traffic.volume, Is.Zero);

        body.Move(Vector3.right * 2f);
        Assert.That(body.transform.position.x, Is.LessThan(5.06f));

        PlacePlayer(5.95f, 1.2f, Vector3.left);
        yield return null;
        yield return null;
        Assert.That(wind.volume, Is.EqualTo(.22f).Within(.001f));
        Assert.That(traffic.volume, Is.EqualTo(.14f).Within(.001f));
        yield return PressInteract();
        Assert.That(door.OpenFraction, Is.EqualTo(1f));
        body.Move(Vector3.left * .85f);
        Assert.That(body.transform.position.x, Is.EqualTo(5.1f).Within(.06f));
        Assert.That(door.TryToggle(body), Is.False, "The door must stay open while the player stands in the opening.");
        body.Move(Vector3.left * .95f);
        Assert.That(body.transform.position.x, Is.LessThan(4.5f));

        PlacePlayer(5.95f, .15f, Vector3.left);
        yield return null;
        yield return PressInteract();
        Assert.That(door.OpenFraction, Is.Zero, "The parked leaf can be reached from the balcony.");

        PlacePlayer(4.15f, 1.2f, Vector3.right);
        yield return null;
        yield return PressInteract();
        Assert.That(door.OpenFraction, Is.EqualTo(1f));
        Assert.That(traffic.volume, Is.GreaterThan(0f));
    }

    [UnityTest]
    public IEnumerator EntryDoorStaysClosedFromBothSides()
    {
        var door = GameObject.Find("Workshop entry door").GetComponent<WorkshopDoor>();
        Assert.That(door.enabled, Is.False);
        PlacePlayer(-3.05f, -3.35f, Vector3.left);
        yield return null;
        Assert.That(door.OpenFraction, Is.Zero);
        body.Move(Vector3.left * 2f);
        Assert.That(body.transform.position.x, Is.GreaterThan(-4.01f));

        yield return PressInteract();
        Assert.That(door.OpenFraction, Is.Zero);
        Assert.That(door.TryToggle(body), Is.False);
        Assert.That(body.GetComponent<InteractionController>().CanInteract, Is.False);

        PlacePlayer(-5.9f, -3.3f, new Vector3(.6f, 0f, -.72f));
        yield return null;
        yield return PressInteract();
        Assert.That(door.OpenFraction, Is.Zero);
        PlacePlayer(-5.9f, -3.35f, Vector3.right);
        yield return null;
        yield return PressInteract();
        Assert.That(door.OpenFraction, Is.Zero);
    }

    [UnityTest]
    public IEnumerator CornerReticleExpandsOnlyForReachableActionsAndEIsUnused()
    {
        var control = Object.FindAnyObjectByType<VentilationSwitch>();
        var interaction = body.GetComponent<InteractionController>();
        var reticle = body.GetComponentInChildren<InteractionReticle>();
        var playerField = typeof(InteractionController).GetField("player",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        playerField.SetValue(interaction, null);
        try { Assert.That(reticle.IsVisible, Is.False); }
        finally { playerField.SetValue(interaction, body.GetComponent<PlayerController>()); }
        PlacePlayer(control.transform.position.x, control.transform.position.z - .9f, Vector3.forward);
        yield return new WaitForSeconds(.3f);
        Assert.That(interaction.CanInteract, Is.True);
        Assert.That(reticle.IsVisible, Is.True);
        Assert.That(reticle.Spread, Is.GreaterThan(9f));
        Assert.That(reticle.rectTransform.anchoredPosition, Is.EqualTo(Vector2.zero));
        Assert.That(reticle.raycastTarget, Is.False);
        Assert.That(reticle.canvasRenderer.GetMesh().vertexCount, Is.GreaterThan(0));
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        Assert.That(control.IsOn, Is.False);
        yield return PressInteract();
        Assert.That(control.IsOn, Is.True);
        var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blocker.transform.position = interaction.View.transform.position + interaction.View.transform.forward * .3f;
        blocker.transform.localScale = Vector3.one * .2f;
        Physics.SyncTransforms();
        yield return new WaitForSeconds(.3f);
        Assert.That(interaction.CanInteract, Is.False);
        Assert.That(reticle.Spread, Is.LessThan(6.2f));
        Object.Destroy(blocker);
    }

    [UnityTest]
    public IEnumerator VentilationSwitchControlsOnlyItsLoopAndIntakeEffect()
    {
        var control = Object.FindAnyObjectByType<VentilationSwitch>();
        var ambience = Object.FindAnyObjectByType<WorkshopAmbience>().transform;
        var ventilation = ambience.Find("Ventilation").GetComponent<AudioSource>();
        var wind = ambience.Find("BalconyWind").GetComponent<AudioSource>();
        var particles = GameObject.Find("Extractor intake particles").GetComponent<ParticleSystem>();
        var indicator = control.transform.Find("Power indicator").GetComponent<Renderer>();
        PlacePlayer(control.transform.position.x, control.transform.position.z - .9f, Vector3.forward);
        yield return null;
        Assert.That(ventilation.mute, Is.True);
        Assert.That(particles.isStopped, Is.True);
        Assert.That(indicator.enabled, Is.False);

        yield return PressInteract();
        Assert.That(ventilation.mute, Is.False);
        Assert.That(particles.particleCount, Is.GreaterThan(0));
        Assert.That(indicator.enabled, Is.True);

        yield return PressInteract();
        Assert.That(ventilation.mute, Is.True);
        Assert.That(particles.particleCount, Is.Zero);
        Assert.That(particles.isStopped, Is.True);
        Assert.That(indicator.enabled, Is.False);
        Assert.That(wind.mute, Is.False);
    }

    void PlacePlayer(float x, float z, Vector3 facing)
    {
        body.enabled = false;
        body.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.LookRotation(facing));
        body.enabled = true;
        Physics.SyncTransforms();
    }

    IEnumerator PressInteract()
    {
        yield return WorkshopTestInput.Interact(.65f);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown() => input.TearDown();
}
