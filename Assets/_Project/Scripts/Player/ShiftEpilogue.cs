using System.Collections;
using UnityEngine;

namespace BORis
{
    // The first demo saved the old window scene as 3 and the finished shift as 4.
    // Keep those saves playable. A note in hand resumes on the supper tray.
    public enum ShiftEnding { None = 0, Close = 1, Supper = 2, Terrace = 3, Finished = 4, Note = 5 }

    internal sealed class ShiftEpilogue : MonoBehaviour
    {
        WorkshopSession session;
        EveningWalk boris;
        EveningFerry ferry;
        InteractionController player;
        SupperGift gift;
        bool ready, listening, invited, watching;
        string speech = "";
        internal bool Carrying { get; private set; }
        internal bool ShowingCredits { get; private set; }
        internal bool ReadingNote => gift?.ReadingNote == true;
        internal bool CanClose => ready && session.Ending == ShiftEnding.Close;
        internal string Speech => speech;
        internal Transform Tray => gift?.Tray;
        internal Transform GuideTarget => session.Ending switch
        {
            ShiftEnding.Close => session.Window.SendButton.transform,
            ShiftEnding.Supper when Carrying => session.BenchTarget,
            ShiftEnding.Supper when ready => Tray,
            ShiftEnding.Note => gift.Note,
            ShiftEnding.Terrace when invited && session.Opening.Balcony.SavedPosition == 0 && (!boris.PlayerOutside || !boris.Arrived)
                => session.Opening.Balcony.transform,
            ShiftEnding.Terrace when invited && !boris.Arrived && (boris.PlayerOutside || boris.PathBlocked) => session.Companion.TalkAnchor,
            _ => null
        };

        internal static bool CanAdvance(ShiftEnding from, ShiftEnding to) => (from, to) switch
        {
            (ShiftEnding.Close, ShiftEnding.Supper) or (ShiftEnding.Supper, ShiftEnding.Note)
                or (ShiftEnding.Note, ShiftEnding.Terrace) or (ShiftEnding.Terrace, ShiftEnding.Finished) => true,
            _ => false
        };

        internal static string Activity(ShiftEnding ending) => ending switch
        {
            ShiftEnding.Close => "Все заказы выданы",
            ShiftEnding.Supper => "Ужин от Боба",
            ShiftEnding.Note => "Записка от клиентов",
            ShiftEnding.Terrace => "Последний паром",
            _ => "Первая смена завершена"
        };

        internal string Goal => session.Ending switch
        {
            ShiftEnding.Close when ready => "Закройте приём кнопкой у ленты",
            ShiftEnding.Supper when Carrying => "Поставьте ужин на коврик верстака",
            ShiftEnding.Supper when ready => "Возьмите поднос у Боба",
            ShiftEnding.Note when !ReadingNote => "Возьмите записку с подноса",
            ShiftEnding.Terrace when invited && !listening && !ReadingNote => TerraceGoal(),
            _ => ""
        };

        string TerraceGoal()
        {
            if (boris.PathBlocked) return "Отойдите в сторону, пропустите Бориса";
            if (session.Opening.Balcony.SavedPosition == 0 && (!boris.Arrived || !boris.PlayerOutside))
                return "Откройте дверь на балкон";
            if (!boris.PlayerOutside) return "Выйдите на балкон с Борисом";
            if (!boris.Arrived) return "Подождите Бориса у перил";
            if (!watching) return "Посмотрите на море слева от маяка";
            return ready && !CanLeave(player.View) ? "Подойдите к Борису у перил" : "";
        }

        internal void Begin(WorkshopSession owner)
        {
            session = owner;
            player = FindAnyObjectByType<InteractionController>();
            boris = gameObject.AddComponent<EveningWalk>();
            if (session.Ending == ShiftEnding.Close)
            {
                StartCoroutine(Invite());
                return;
            }

            gift = new SupperGift(owner);
            if (session.Ending == ShiftEnding.Supper)
            {
                session.Opening.CloseReception();
                gift.Present(1, 1);
                ready = true;
            }
            else
            {
                gift.Place();
                if (session.Ending == ShiftEnding.Terrace) StartCoroutine(ToBalcony(false));
                else if (session.Ending == ShiftEnding.Finished) boris.Begin(session, true);
            }
        }

        bool InRoom => player && !player.IsAtEquipmentShop && !player.IsAtOrderDesk
            && !player.ReadingJournal && !player.ReadingCard && !ReadingNote && Time.timeScale > 0;

        IEnumerator Say(string text, float seconds)
        {
            speech = text;
            for (float t = 0; t < seconds; )
            {
                if (InRoom) t += Time.deltaTime;
                yield return null;
            }
            speech = "";
        }

        IEnumerator Invite()
        {
            yield return new WaitForSeconds(3.2f);
            yield return new WaitUntil(() => InRoom);
            boris.AtCounter(session);
            yield return Say("Борис · Ну что, напарник… Закроем на сегодня?", 3.9f);
            ready = true;
        }

        internal bool TryClose(out string reason)
        {
            reason = "";
            if (!CanClose) return false;
            if (!session.AdvanceEnding(ShiftEnding.Supper, out reason)) return false;
            ready = false;
            session.Opening.CloseReception();
            WorkshopAudio.Play(WorkshopSound.OpenSign, .26f);
            StartCoroutine(Delivery());
            return true;
        }

        IEnumerator Delivery()
        {
            yield return new WaitForSeconds(2.4f);
            session.Window.Ring();
            yield return new WaitForSeconds(.75f);
            yield return Say("Борис · Странно… Я же закрыл приём.", 3.2f);
            gift = new SupperGift(session);
            yield return session.Window.BringSupper(gift, true);
            yield return Say("Боб · А я сегодня по другому поводу.", 3.2f);
            WorkshopAudio.Play(WorkshopSound.BorisServo, .16f, Tray.position);
            for (float t = 0; t < 1; t += Time.deltaTime / 1.35f)
            {
                gift.Present(1, t);
                yield return null;
            }
            gift.Present(1, 1);
            yield return Say("Боб · Вы ведь с самого утра здесь? Держите, пока горячее.", 4.5f);
            ready = true;
        }

        internal string ActionFor(Camera view, bool button)
        {
            if (!listening && !ShowingCredits && speech.Length == 0 &&
                (session.Ending is ShiftEnding.Note or ShiftEnding.Finished || invited)
                && gift.AimingAtNote(view)) return "Взять записку";
            if (!ready) return "";
            return session.Ending switch
            {
                ShiftEnding.Close when button => "Закрыть приём",
                ShiftEnding.Supper when Carrying => gift.AimingAtMat(view) ? "Поставить поднос" : "",
                ShiftEnding.Supper when gift.AimingAtTray(view) => "Взять поднос",
                ShiftEnding.Terrace when CanLeave(view) => "На паром с Борисом",
                _ => ""
            };
        }

        internal bool Interact(Camera view, bool button, out string error)
        {
            error = "";
            if (ActionFor(view, button).Length == 0) return false;
            if (session.Ending == ShiftEnding.Close) return TryClose(out error);
            if (session.Ending == ShiftEnding.Supper && !Carrying)
            {
                Carrying = true;
                gift.Carry(view);
                WorkshopAudio.Play(WorkshopSound.PartPickUp, .24f);
                StartCoroutine(Farewell());
                return true;
            }
            if (Carrying)
            {
                if (!session.AdvanceEnding(ShiftEnding.Note, out error)) return false;
                Carrying = ready = false;
                gift.Place();
                return true;
            }
            if (gift.AimingAtNote(view))
            {
                gift.ReadNote(true);
                WorkshopAudio.Play(WorkshopSound.PaperLift, .22f);
                return true;
            }
            ready = false;
            listening = true;
            StartCoroutine(LastFerry());
            return true;
        }

        IEnumerator Farewell()
        {
            yield return new WaitForSeconds(.75f);
            yield return session.Window.BringSupper(gift, false);
        }

        internal void PutBackNote(out string reason)
        {
            reason = "";
            if (!ReadingNote) return;
            gift.ReadNote(false);
            WorkshopAudio.Play(WorkshopSound.PaperLift, .12f);
            if (session.Ending == ShiftEnding.Note && session.AdvanceEnding(ShiftEnding.Terrace, out reason))
                StartCoroutine(ToBalcony(true));
        }

        bool CanLeave(Camera view)
        {
            if (!boris.PlayerOutside) return false;
            Vector3 towardsBoris = session.Companion.TalkAnchor.position - view.transform.position;
            return view.transform.forward.z > .62f || towardsBoris.sqrMagnitude < 10f
                && Vector3.Dot(towardsBoris.normalized, view.transform.forward) > .78f;
        }

        bool LookingTowardsChannel()
        {
            // Keep the first lights in frame. A glance straight down from the rail
            // or towards the opposite end of the coast should not start the pass.
            Vector3 left = player.View.WorldToViewportPoint(ferry.Position);
            return left.z > 0 && left.x > -.04f && left.x < .75f && left.y > .12f && left.y < .88f;
        }

        IEnumerator ToBalcony(bool justRead)
        {
            if (justRead) yield return Say("Борис · А ведь раньше нам только счета присылали.", 4.3f);
            yield return new WaitForSeconds(justRead ? 1.5f : 2.4f);
            yield return new WaitUntil(() => InRoom);
            ferry = gameObject.AddComponent<EveningFerry>();
            ferry.Begin(session, true);
            yield return new WaitForSeconds(1.65f);
            session.Opening.ReserveBalcony(true);
            boris.AtCounter(session);
            yield return Say("Борис · Слышишь? Пойдём на балкон. Хочу тебе кое-что показать.", 4.6f);
            invited = true;
            boris.Begin(session, false);
            yield return new WaitUntil(() => boris.Arrived);
            session.Opening.ReserveBalcony(false);

            // The ferry only enters the channel when the two of us can see it.
            // Let it sail out of sight without ever expiring the last interaction.
            yield return new WaitUntil(() => InRoom && boris.PlayerOutside && LookingTowardsChannel());
            watching = true;
            ferry.StartPass();
            yield return new WaitForSeconds(6);
            yield return new WaitUntil(() => InRoom && boris.PlayerOutside);
            string sighting = ferry.PassSeconds < 15 ? "Вон он, слева. Последний паром."
                : ferry.PassSeconds < ferry.Duration - 5 ? "Вон он. Последний паром."
                : "Это был последний паром.";
            yield return Say("Борис · " + sighting, 4.4f);
            yield return new WaitForSeconds(2.7f);
            yield return new WaitUntil(() => InRoom && boris.PlayerOutside);
            yield return Say("Борис · Помнишь, как мы к нему бегали?", 4.5f);
            ready = true;
        }

        IEnumerator LastFerry()
        {
            var theme = gameObject.AddComponent<AudioSource>();
            theme.clip = Resources.Load<AudioClip>("WorkshopSounds/FirstLight");
            theme.pitch = .9f;
            WorkshopMix.Set(theme, .18f, WorkshopMix.Channel.Music);
            theme.Play();
            yield return new WaitForSeconds(1.7f);
            yield return Say("Мастер · Как думаешь, успеем?", 3.2f);
            boris.LookAtPlayer();
            yield return new WaitForSeconds(.85f);
            yield return Say("Борис · Смотря как ты мне ноги приварил.", 4.3f);
            yield return new WaitForSeconds(1.3f);
            listening = false;
            if (!session.AdvanceEnding(ShiftEnding.Finished, out var reason))
            {
                Destroy(theme);
                yield return Say("C-07 · " + reason, 5);
                ready = true;
                yield break;
            }
            ShowingCredits = true;
            var credits = gameObject.AddComponent<ShiftCredits>();
            yield return credits.Show(session, ferry);
            Destroy(credits);
            Destroy(theme);
            ShowingCredits = false;
        }

        internal bool InDialogue => listening;
        void LateUpdate()
        {
            if (Carrying && player && Time.timeScale > 0) gift.Carry(player.View);
        }

        void OnDestroy() => gift?.Dispose();
    }
}
