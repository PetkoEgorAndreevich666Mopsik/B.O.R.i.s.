using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class WorkshopMixTests
{
    (float master, float music, float effects, float ambience, float voices) previous;
    bool paused;
    float speed;

    [SetUp]
    public void Remember()
    {
        previous = WorkshopMix.Current;
        paused = AudioListener.pause;
        speed = Time.timeScale;
        Assert.That(System.Environment.GetEnvironmentVariable("BORIS_SAVE_PATH"), Is.Not.Null.And.Not.Empty);
    }

    [UnityTearDown]
    public IEnumerator Restore()
    {
        WorkshopMix.StopPreview();
        WorkshopMix.Apply(previous.master, previous.music, previous.effects, previous.ambience, previous.voices);
        AudioListener.pause = paused;
        Time.timeScale = speed;
        yield return SceneManager.LoadSceneAsync("main_menu");
    }

    [UnityTest]
    public IEnumerator ChannelChangesReachPlayingDialogueMotorAndMusicWithoutRestarting()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            introductionAtWorkbench = true, introductionCleanZones = 7,
            introductionRepair = new IntroductionRepair
            {
                drive = IntroductionDrive.Replacement, powerObserved = true, soldered = true, tested = true
            }
        }, out var reason), Is.True, reason);
        WorkshopMix.Apply(.8f, .5f, .25f, 1, 0);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
        var coast = session.Opening.GetComponent<CoastReveal>();
        var music = coast.GetComponent<AudioSource>();
        var motor = coast.Pendant.GetComponent<AudioSource>();
        Assert.That(session.ActiveRobot.TryTalk(), Is.True);
        yield return new WaitForSeconds(.46f);
        var voice = session.ActiveRobot.TalkAnchor.GetComponent<AudioSource>();
        Assert.That(voice.isPlaying, Is.True);
        Assert.That(voice.volume, Is.Zero);
        Assert.That(music.volume, Is.EqualTo(.26f * .5f).Within(.0001f));
        Assert.That(motor.volume, Is.EqualTo(.24f * .25f).Within(.0001f));
        WorkshopMix.Apply(.4f, 0, 0, 1, .75f);
        Assert.That(AudioListener.volume, Is.EqualTo(.4f).Within(.0001f));
        Assert.That(music.volume + motor.volume, Is.Zero);
        Assert.That(voice.volume, Is.EqualTo(.64f * .75f).Within(.0001f));
        Assert.That(voice.isPlaying, Is.True);
        WorkshopMix.Apply(1, 1, 1, 1, 1);
        Assert.That(music.volume, Is.EqualTo(.26f).Within(.0001f));
        Assert.That(motor.volume, Is.EqualTo(.24f).Within(.0001f));
    }

    [UnityTest]
    public IEnumerator PauseDucksRoomAndAllowsOnlyVolumeControlledPreviews()
    {
        WorkshopMix.Apply(1, .5f, .6f, .7f, .8f);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        var room = Object.FindAnyObjectByType<WorkshopAmbience>();
        var fan = room.transform.Find("Ventilation").GetComponent<AudioSource>();
        bool switchedOff = fan.mute;
        float normal = fan.volume;
        Assert.That(normal, Is.Positive);
        AudioListener.pause = true;
        Time.timeScale = 0;
        yield return new WaitForSecondsRealtime(.4f);
        Assert.That(fan.ignoreListenerPause, Is.True);
        Assert.That(fan.volume, Is.EqualTo(normal * .22f).Within(.0001f));
        WorkshopMix.Preview(0);
        Assert.That(GameObject.Find("Sound preview"), Is.Null);
        float[] expected = { 0, .26f * .5f, .18f * .6f, .165f * .7f, .64f * .8f };
        for (int i = 1; i < expected.Length; i++)
        {
            WorkshopMix.Preview(i);
            var sample = GameObject.Find("Sound preview").GetComponent<AudioSource>();
            Assert.That(sample.ignoreListenerPause && !sample.ignoreListenerVolume, Is.True);
            Assert.That(sample.isPlaying, Is.True, $"Preview {i}");
            Assert.That(sample.volume, Is.EqualTo(expected[i]).Within(.0001f));
            WorkshopMix.StopPreview();
            Assert.That(sample.isPlaying, Is.False);
        }
        WorkshopMix.Apply(0, 1, 1, 0, 1);
        WorkshopAudio.Play(WorkshopSound.UiClick, .2f);
        var click = GameObject.Find("Workshop audio/UiClick").GetComponent<AudioSource>();
        Assert.That(click.ignoreListenerPause && !click.ignoreListenerVolume, Is.True);
        Assert.That(AudioListener.volume, Is.Zero);
        Assert.That(fan.volume, Is.Zero);
        Assert.That(fan.mute, Is.EqualTo(switchedOff), "Settings must not toggle the physical switch");
        WorkshopMix.Apply(1, .5f, .6f, .7f, .8f);
        AudioListener.pause = false;
        Time.timeScale = 1;
        yield return new WaitForSecondsRealtime(.4f);
        Assert.That(fan.volume, Is.EqualTo(normal).Within(.0001f));
    }

    [UnityTest]
    public IEnumerator MenuScoreLoopsAndRespondsToBothSlidersWithoutASecondTrack()
    {
        yield return SceneManager.LoadSceneAsync("main_menu");
        WorkshopMix.Apply(1, 1, 1, 0, 1);
        var sources = GameObject.Find("MenuBackdrop").GetComponents<AudioSource>();
        Assert.That(sources, Has.Length.EqualTo(1));
        var music = sources[0];
        Assert.That(music.loop && music.isPlaying && !music.ignoreListenerVolume, Is.True);
        Assert.That(music.clip.name, Is.EqualTo("BeforeTheShift"));
        yield return new WaitForSecondsRealtime(1.6f);
        float level = music.volume;
        Assert.That(level, Is.Positive);
        int position = music.timeSamples;
        WorkshopMix.Apply(.5f, .25f, 1, 1, 1);
        WorkshopMix.Preview(0);
        WorkshopMix.Preview(1);
        Assert.That(GameObject.Find("Sound preview"), Is.Null);
        Assert.That(AudioListener.volume * music.volume, Is.EqualTo(level / 8).Within(.0001f));
        WorkshopMix.Apply(1, 0, 1, 1, 1);
        Assert.That(music.volume, Is.Zero);
        WorkshopMix.Apply(1, 1, 1, 1, 1);
        WorkshopMix.Preview(3);
        yield return new WaitForSecondsRealtime(.23f);
        Assert.That(music.volume, Is.LessThan(level * .4f));
        WorkshopMix.Preview(0);
        Assert.That(GameObject.Find("Sound preview").GetComponent<AudioSource>().isPlaying, Is.False);
        yield return new WaitForSecondsRealtime(.6f);
        Assert.That(music.volume, Is.EqualTo(level).Within(.0001f));
        Assert.That(music.timeSamples, Is.GreaterThan(position));
        music.time = music.clip.length - .15f;
        yield return new WaitForSecondsRealtime(.45f);
        Assert.That(music.isPlaying, Is.True);
        Assert.That(music.time, Is.InRange(.01f, 1.5f));
    }

    [UnityTest]
    public IEnumerator SliderAuditionsHaveDistinctSoundsAndCleanEdges()
    {
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        WorkshopMix.Apply(1, 1, 0, 1, 1);
        var expected = new[]
        {
            ("FirstLight preview", 4.68f), ("BorisServo preview", .64f),
            ("WorkshopPower preview", 4.6f), ("BorisStay preview", 1.09f)
        };
        for (int i = 0; i < expected.Length; i++)
        {
            WorkshopMix.Preview(i + 1);
            var source = GameObject.Find("Sound preview").GetComponent<AudioSource>();
            var clip = source.clip;
            Assert.That(clip.name, Is.EqualTo(expected[i].Item1));
            Assert.That(clip.length, Is.EqualTo(expected[i].Item2).Within(.001f));
            Assert.That(source.volume == 0, Is.EqualTo(i == 1), "Only the effects channel is muted");
            var edge = new float[clip.channels];
            foreach (int offset in new[] { 0, clip.samples - 1 })
            {
                Assert.That(clip.GetData(edge, offset), Is.True);
                foreach (float value in edge) Assert.That(Mathf.Abs(value), Is.LessThan(.0001f), clip.name);
            }
        }
    }
}
