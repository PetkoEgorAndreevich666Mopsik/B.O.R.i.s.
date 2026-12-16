using System.Collections;
using UnityEngine;

namespace BORis
{
    public enum ArmProbe { None, NoPower, Silent, Response }

    public sealed partial class RobotRepair
    {
        public ArmProbe LastProbe { get; private set; }
        public bool IsProbing { get; private set; }
        public int CompletedProbes { get; private set; }
        internal bool NeedsOpenInspection => InstalledDrive == null || InstalledDrive.WasInitiallyInstalled
            || LastProbe == ArmProbe.Silent && !solderJoint.IsRepaired;
        public string ProbeReading => LastProbe switch
        {
            ArmProbe.NoPower => "на приводе нет питания",
            ArmProbe.Silent => "питание есть, рука не отвечает",
            ArmProbe.Response => "рука откликнулась",
            _ => ""
        };

        void LateUpdate()
        {
            if (IsIntroduction) UpdateSignalPath();
        }

        // This brief movement is a measurement. Only a closed, clean assembly can wake Boris.
        IEnumerator ProbeArm()
        {
            IsProbing = true;
            ArmProbe result = !HasDrivePower ? ArmProbe.NoPower : IsFunctional ? ArmProbe.Response : ArmProbe.Silent;
            bool responds = result == ArmProbe.Response;
            PulseSignal(responds);
            bool lifting = false, rolling = false;
            if (responds) PrepareProbeWrist();
            float duration = responds ? 1.90f : 1.35f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (responds && t >= .32f)
                {
                    if (!lifting) WorkshopAudio.Play(WorkshopSound.BorisServo, .2f, shoulder.position);
                    lifting = true;
                    float angle = 36f * (Ease(t, .32f, .88f) - Ease(t, 1.34f, duration));
                    // Sweep across the empty mat, clear of the soldering station.
                    // The longer stroke toward the head belongs to the wake-up test.
                    shoulder.localRotation = restingShoulder * Quaternion.AngleAxis(-angle, Vector3.forward);
                    if (probeWrist != null && t >= .93f)
                    {
                        if (!rolling) WorkshopAudio.Play(WorkshopSound.BorisServo, .09f,
                            probeWrist.TransformPoint(.57f, 0, 0));
                        rolling = true;
                        float roll = 38f * (Ease(t, .93f, 1.14f) - Ease(t, 1.22f, 1.46f));
                        probeWrist.localRotation = Quaternion.AngleAxis(roll, Vector3.right);
                    }
                }
                yield return null;
            }
            ResetProbeWrist();
            shoulder.localRotation = restingShoulder;
            LastProbe = result;
            CompletedProbes++;
            IsProbing = false;
            testRoutine = null;
            if (!responds) WorkshopAudio.Play(WorkshopSound.TestFailed, .16f);
        }

        internal enum AdviceStage { Assembly, Cleaning, Cover, Empty, Original, Fastening, Power, Signal, Retest, Close }
        internal AdviceStage CurrentAdviceStage
        {
            get
            {
                if (IsTesting || CanTalk || HasSpoken) return AdviceStage.Assembly;
                if (!CheckCleaning(out _)) return AdviceStage.Cleaning;
                if (cover.IsInstalled) return AdviceStage.Cover;
                var drive = InstalledDrive;
                if (drive == null) return AdviceStage.Empty;
                if (drive.WasInitiallyInstalled) return AdviceStage.Original;
                if (!FullyTightened(drive)) return AdviceStage.Fastening;
                if (LastProbe == ArmProbe.Response) return AdviceStage.Close;
                if (solderJoint.IsRepaired) return AdviceStage.Retest;
                return LastProbe == ArmProbe.Silent ? AdviceStage.Signal : AdviceStage.Power;
            }
        }

        string IntroductionAdvice(int level)
        {
            var stage = CurrentAdviceStage;
            if (stage == AdviceStage.Cleaning || IsTesting) return IntroductionHint;
            if (stage == AdviceStage.Assembly)
            {
                if (level == 1) return HasSpoken ? "На каждой опоре есть шов." : "Посмотрите на лицо Бориса.";
                if (level == 2) return HasSpoken ? "Все три шва замкнуты?" : "Глаза Бориса загорелись?";
                return IntroductionHint;
            }
            if (stage == AdviceStage.Cover)
            {
                if (level == 1) return "По краям крышки четыре винта.";
                if (level == 2) return IsFunctional ? "Все головки винтов утоплены?"
                    : "Крышка снимается, когда все винты в лотке.";
                return IsFunctional ? "Закрепите крышку и нажмите треугольник."
                    : "Выкрутите четыре винта и снимите крышку для осмотра.";
            }
            if (stage is AdviceStage.Empty or AdviceStage.Original)
            {
                if (level == 1) return stage == AdviceStage.Empty ? "Гнездо привода пусто." : "В лотке лежит второй привод.";
                if (level == 2) return "Стенд питает привод отдельно от платы. Оба вала вращаются одинаково?";
                if (stage == AdviceStage.Original)
                    return "Отключите жёлтый разъём, освободите два винта и замените исходный привод запасным.";
                return SettingsMenu.ToggleHoldEnabled
                    ? "Нажмите на запасной привод, затем на гнездо. Затяните оба винта."
                    : "Перетащите запасной привод в гнездо и затяните оба винта.";
            }
            if (stage == AdviceStage.Fastening)
            {
                if (level == 1) return "У привода два крепления.";
                if (level == 2) return "Сравните высоту головок винтов с кромкой привода.";
                return "Вставьте и затяните оба винта привода.";
            }
            if (stage == AdviceStage.Close)
            {
                if (level == 1) return "Рука уже двигалась при открытом корпусе.";
                if (level == 2) return "Повторится ли движение под крышкой?";
                return connector.IsConnected ? "Установите крышку и проведите полную проверку." : "Перед сборкой верните питание.";
            }
            if (stage == AdviceStage.Retest)
            {
                if (level == 1) return "Посмотрите на индикатор у разъёма.";
                if (level == 2) return "При включённом питании сравните движение руки с последней пробой.";
                return connector.IsConnected ? "Повторите пробу руки." : "Верните питание и повторите пробу руки.";
            }
            if (level == 1) return stage == AdviceStage.Signal ? "Питание и команда на движение идут разными путями."
                : "Полоска под разъёмом показывает только питание.";
            if (level == 2) return stage == AdviceStage.Signal
                ? "Проследите путь сигнала от платы к разъёму привода."
                : "Подключите разъём и нажмите треугольник. Сравните индикатор питания с движением руки.";
            return "Под приводом разрыв. " + (connector.IsConnected ? "Отключите разъём. " : "")
                + "Проведите паяльником по всей дорожке и повторите пробу с питанием.";
        }
    }
}
