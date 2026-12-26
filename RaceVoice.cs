using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using WfSystem.Sound;

namespace CRC3D3.FieldJump
{
    internal enum RaceScene
    {
        Drift = 0,
        Passed = 1,
        Overtaken = 2,
        Bump = 3,
        Start = 4,
        Jump = 5,
        Recover = 6,
        Win = 7,
        Lose = 8
    }

    internal sealed class RaceVoice
    {
        private const float QuietSeconds = 3f;
        private const float CutFadeSeconds = .15f;
        private const float SilenceToPeak = .01f;
        private const float LeadInSeconds = .02f;
        private static readonly Func<string, bool, ISoundFile> OpenSound =
            AccessTools.MethodDelegate<Func<string, bool, ISoundFile>>(
                AccessTools.Method(typeof(SoundPlayerCharacterVoice), "CreateSoundFile"));
        private static readonly Action<NativeSoundFileBase, float[]> ReadSound =
            AccessTools.MethodDelegate<Action<NativeSoundFileBase, float[]>>(
                AccessTools.Method(typeof(NativeSoundFileBase), "OnAudioRead"));
        internal static readonly Dictionary<RaceScene, string> Labels = new Dictionary<RaceScene, string>
        {
            [RaceScene.Start] = "スタートしたとき",
            [RaceScene.Jump] = "ジャンプしたとき",
            [RaceScene.Bump] = "壁や対戦メイドにぶつかったとき",
            [RaceScene.Recover] = "直前のゲートに戻ったとき",
            [RaceScene.Passed] = "対戦メイドを抜いたとき",
            [RaceScene.Overtaken] = "対戦メイドに抜かれたとき",
            [RaceScene.Drift] = "ドリフトを決めたとき",
            [RaceScene.Win] = "1位でゴールしたとき",
            [RaceScene.Lose] = "2位以下でゴールしたとき"
        };
        internal static readonly Dictionary<string, Dictionary<RaceScene, string>> Defaults =
            new Dictionary<string, Dictionary<RaceScene, string>>
            {
                ["a3"] = new Dictionary<RaceScene, string>
                {
                    [RaceScene.Start] = "C01_09101, C01_09186, C01_09283",
                    [RaceScene.Jump] = "C01_09165, C01_09194, C01_09473:0.6",
                    [RaceScene.Bump] = "C01_07723, C01_09104, C01_09105",
                    [RaceScene.Recover] = "C01_09110, C01_09163, C01_09282",
                    [RaceScene.Passed] = "C01_09107, C01_09108, C01_09261",
                    [RaceScene.Overtaken] = "C01_09264, C01_09268, C01_09269",
                    [RaceScene.Drift] = "C01_09175, C01_09181, C01_09183",
                    [RaceScene.Win] = "C01_09111, C01_09113, C01_09796_R, C01_09816",
                    [RaceScene.Lose] = "C01_09243, C01_09276, C01_09816"
                },
                ["b3"] = new Dictionary<RaceScene, string>
                {
                    [RaceScene.Start] = "C02_08438, C02_08440, C02_08447, C02_08589",
                    [RaceScene.Jump] = "C02_08471:0.45, C02_08500, C02_09152",
                    [RaceScene.Bump] = "C02_08441, C02_08442:2, C02_08590, C02_09185",
                    [RaceScene.Recover] = "C02_08469, C02_08526, C02_08588",
                    [RaceScene.Passed] = "C02_08445, C02_08446, C02_08571",
                    [RaceScene.Overtaken] = "C02_08570, C02_08574, C02_08575",
                    [RaceScene.Drift] = "C02_08465, C02_08481, C02_08484",
                    [RaceScene.Win] = "C02_08448, C02_08450, C02_09142, C02_09162",
                    [RaceScene.Lose] = "C02_08443, C02_08582, C02_09162"
                },
                ["c3"] = new Dictionary<RaceScene, string>
                {
                    [RaceScene.Start] = "C03_08225, C03_08373, C03_08392",
                    [RaceScene.Jump] = "C03_08286, C03_08322:0.55, C03_08433:0.36",
                    [RaceScene.Bump] = "C03_08226, C03_08227, C03_09011:2.5, C03_09133:2.46",
                    [RaceScene.Recover] = "C03_08255, C03_08260, C03_08392",
                    [RaceScene.Passed] = "C03_08230, C03_08231, C03_08358",
                    [RaceScene.Overtaken] = "C03_08357, C03_08360, C03_08361",
                    [RaceScene.Drift] = "C03_08267, C03_08354, C03_08390",
                    [RaceScene.Win] = "C03_08235, C03_08284, C03_08949",
                    [RaceScene.Lose] = "C03_08228, C03_08368, C03_08949"
                },
                ["d3"] = new Dictionary<RaceScene, string>
                {
                    [RaceScene.Start] = "C04_08558, C04_08719, C04_08720",
                    [RaceScene.Jump] = "C04_08601, C04_08630, C04_09914:0.7",
                    [RaceScene.Bump] = "C04_08571, C04_08585:3.2, C04_09657:2.25, C04_09779:3.67",
                    [RaceScene.Recover] = "C04_08599, C04_08656, C04_08718",
                    [RaceScene.Passed] = "C04_08574, C04_08575, C04_08701",
                    [RaceScene.Overtaken] = "C04_08572, C04_08700, C04_08704",
                    [RaceScene.Drift] = "C04_08617, C04_08620, C04_08626",
                    [RaceScene.Win] = "C04_08578, C04_08580, C04_09595",
                    [RaceScene.Lose] = "C04_08573, C04_08679, C04_09595"
                }
            };
        private static readonly Dictionary<RaceScene, string> lastLines = new Dictionary<RaceScene, string>();
        private static readonly Dictionary<string, bool> available = new Dictionary<string, bool>();
        private static Maid speaker;
        private static float cutAt;
        private RaceScene current;
        private float speakUntil, quietUntil, driftUntil;

        internal static ConfigFile Settings { get; private set; }

        internal RaceVoice() => LoadSettings();

        internal static void LoadSettings()
        {
            var file = new ConfigFile(Path.Combine(Paths.ConfigPath, "FieldJump", "voices.cfg"), false)
            {
                SaveOnConfigSet = false
            };
            foreach (var cast in Defaults)
                foreach (var scene in Labels)
                    file.Bind(cast.Key, scene.Key.ToString(), cast.Value[scene.Key],
                        $"{scene.Value}の声。ID をカンマで区切る。ID:秒 でその位置で止める。空なら無言");
            file.Save();
            Settings = file;
            available.Clear();
        }

        internal void Say(Maid maid, RaceScene scene)
        {
            if (maid == null || Quiet(scene) || !Settings.TryGetEntry<string>(
                maid.baseStatus.castActor?.castReplaceText ?? "", scene.ToString(), out var entry))
                return;
            var lines = Array.FindAll(Split(entry.Value), line => IsAvailable(Parse(line).Id));
            if (lines.Length == 0)
                return;
            lastLines.TryGetValue(scene, out var last);
            var others = Array.FindAll(lines, line => line != last);
            if (others.Length > 0)
                lines = others;
            string picked = lines[UnityEngine.Random.Range(0, lines.Length)];
            var (id, cut) = Parse(picked);
            if (!Play(maid, id, cut, out float seconds))
                return;
            lastLines[scene] = picked;
            speakUntil = Time.time + seconds;
            if (scene == RaceScene.Drift)
            {
                driftUntil = speakUntil;
                return;
            }
            driftUntil = Mathf.Min(driftUntil, Time.time);
            current = scene;
            quietUntil = speakUntil + QuietSeconds;
        }

        private static bool IsAvailable(string id)
        {
            if (available.TryGetValue(id, out bool found))
                return found;
            using (var sound = OpenSound(id + ".ogg", true))
                found = sound?.isVailed == true;
            if (!found)
                Plugin.Log.LogWarning($"ゲームに無いボイスを候補から外します: {id}");
            return available[id] = found;
        }

        private bool Quiet(RaceScene scene)
        {
            if (Time.time < speakUntil && scene < RaceScene.Recover)
                return true;
            return scene == RaceScene.Drift ? Time.time < driftUntil + QuietSeconds :
                Time.time < quietUntil && scene <= current;
        }

        internal static string[] Split(string lines) =>
            Array.FindAll(Array.ConvertAll(lines.Split(','), line => line.Trim()), line => line != "");

        internal static (string Id, float Cut) Parse(string line)
        {
            var parts = line.Split(':');
            float cut = 0f;
            if (parts.Length > 1 && !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out cut))
                Plugin.Log.LogWarning($"voices.cfg の秒数を読めないため最後まで再生します: {line}");
            return (parts[0].Trim(), cut);
        }

        internal static bool Play(Maid maid, string id, float cut, out float seconds)
        {
            seconds = 0f;
            if (!GameMain.SoundManager.PlayVoice(maid, id + ".ogg"))
            {
                Plugin.Log.LogWarning($"ボイスを再生できません: {id}");
                return false;
            }
            var (start, end) = FindVoice(id + ".ogg");
            GameMain.SoundManager.voicePlayer.GetPlayer(maid).time = start;
            seconds = (cut > 0f ? Mathf.Min(cut, end) : end) - start;
            speaker = maid;
            cutAt = cut;
            return true;
        }

        private static (float Start, float End) FindVoice(string fileName)
        {
            using var sound = (NativeSoundFileBase)OpenSound(fileName, true);
            var clip = sound.clip;
            int rate = clip.frequency * clip.channels;
            var samples = new float[clip.samples * clip.channels];
            sound.Seek(0);
            ReadSound(sound, samples);
            float silence = SilenceToPeak * Mathf.Max(Mathf.Max(samples), -Mathf.Min(samples));
            int start = Array.FindIndex(samples, sample => Mathf.Abs(sample) > silence);
            int end = Array.FindLastIndex(samples, sample => Mathf.Abs(sample) > silence);
            return (Mathf.Max(0f, start / (float)rate - LeadInSeconds), end / (float)rate);
        }

        internal static void Update()
        {
            if (cutAt <= 0f)
                return;
            var player = GameMain.SoundManager.voicePlayer.GetPlayer(speaker);
            if (player.isPlaying && player.time < cutAt)
                return;
            cutAt = 0f;
            player.Stop(CutFadeSeconds);
        }
    }
}
