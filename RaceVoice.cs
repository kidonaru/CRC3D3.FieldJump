using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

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
        private const float QuietSeconds = 5f;
        private const float CutFadeSeconds = .05f;
        private static readonly Dictionary<RaceScene, string> Labels = new Dictionary<RaceScene, string>
        {
            [RaceScene.Start] = "スタート前",
            [RaceScene.Jump] = "ジャンプしたとき",
            [RaceScene.Bump] = "壁や対戦メイドにぶつかったとき",
            [RaceScene.Recover] = "直前のゲートに戻ったとき",
            [RaceScene.Passed] = "対戦メイドを抜いたとき",
            [RaceScene.Overtaken] = "対戦メイドに抜かれたとき",
            [RaceScene.Drift] = "長いドリフトを決めたとき",
            [RaceScene.Win] = "1位でゴールしたとき",
            [RaceScene.Lose] = "2位以下でゴールしたとき"
        };
        private static readonly Dictionary<string, (string Name, Dictionary<RaceScene, string> Lines)> Defaults =
            new Dictionary<string, (string, Dictionary<RaceScene, string>)>
            {
                ["a3"] = ("a3", new Dictionary<RaceScene, string>
                {
                    [RaceScene.Start] = "C01_09101, C01_09186, C01_09283",
                    [RaceScene.Jump] = "C01_09165, C01_09194, C01_09249:0.73",
                    [RaceScene.Bump] = "C01_09104:0.81, C01_10151:0.6, C01_12393:0.7",
                    [RaceScene.Recover] = "C01_09110, C01_09163, C01_09282",
                    [RaceScene.Passed] = "C01_09107, C01_09108, C01_09261",
                    [RaceScene.Overtaken] = "C01_09264, C01_09268, C01_09269",
                    [RaceScene.Drift] = "C01_09175, C01_09181, C01_09183",
                    [RaceScene.Win] = "C01_09111, C01_09113, C01_09796_R, C01_09816",
                    [RaceScene.Lose] = "C01_09243, C01_09276, C01_09816"
                }),
                ["b3"] = ("b3", new Dictionary<RaceScene, string>
                {
                    [RaceScene.Start] = "C02_08438, C02_08440, C02_08447, C02_08589",
                    [RaceScene.Jump] = "C02_08500, C02_08609:0.47, C02_09152",
                    [RaceScene.Bump] = "C02_08441:0.75, C02_08526:1.1, C02_08584:0.55",
                    [RaceScene.Recover] = "C02_08469, C02_08526, C02_08588",
                    [RaceScene.Passed] = "C02_08445, C02_08446, C02_08571",
                    [RaceScene.Overtaken] = "C02_08570, C02_08574, C02_08575",
                    [RaceScene.Drift] = "C02_08465, C02_08481, C02_08484",
                    [RaceScene.Win] = "C02_08448, C02_08450, C02_09142, C02_09162",
                    [RaceScene.Lose] = "C02_08443, C02_08582, C02_09162"
                }),
                ["c3"] = ("c3", new Dictionary<RaceScene, string>
                {
                    [RaceScene.Start] = "C03_08225, C03_08373, C03_08392",
                    [RaceScene.Jump] = "C03_08252:0.92, C03_08286, C03_08433:0.65",
                    [RaceScene.Bump] = "C03_08226:0.54, C03_08362:0.49, C03_09133:0.62",
                    [RaceScene.Recover] = "C03_08255, C03_08260, C03_08392",
                    [RaceScene.Passed] = "C03_08230, C03_08231, C03_08358",
                    [RaceScene.Overtaken] = "C03_08357, C03_08360, C03_08361",
                    [RaceScene.Drift] = "C03_08267, C03_08354, C03_08390",
                    [RaceScene.Win] = "C03_08235, C03_08284, C03_08949",
                    [RaceScene.Lose] = "C03_08228, C03_08368, C03_08949"
                }),
                ["d3"] = ("d3", new Dictionary<RaceScene, string>
                {
                    [RaceScene.Start] = "C04_08558, C04_08719, C04_08720",
                    [RaceScene.Jump] = "C04_08601, C04_08630, C04_08648:0.6",
                    [RaceScene.Bump] = "C04_08571:0.77, C04_09657:0.96, C04_09779:0.84",
                    [RaceScene.Recover] = "C04_08599, C04_08656, C04_08718",
                    [RaceScene.Passed] = "C04_08574, C04_08575, C04_08701",
                    [RaceScene.Overtaken] = "C04_08572, C04_08700, C04_08704",
                    [RaceScene.Drift] = "C04_08617, C04_08620, C04_08626",
                    [RaceScene.Win] = "C04_08578, C04_08580, C04_09595",
                    [RaceScene.Lose] = "C04_08573, C04_08679, C04_09595"
                })
            };
        private static readonly Dictionary<RaceScene, string> lastLines = new Dictionary<RaceScene, string>();
        private readonly ConfigFile settings = LoadSettings();
        private Maid speaker;
        private RaceScene current;
        private float quietUntil, cutAt;

        internal static ConfigFile LoadSettings()
        {
            var file = new ConfigFile(Path.Combine(Paths.ConfigPath, "FieldJump", "voices.cfg"), false)
            {
                SaveOnConfigSet = false
            };
            foreach (var cast in Defaults)
                foreach (var scene in Labels)
                    file.Bind(cast.Key, scene.Key.ToString(), cast.Value.Lines[scene.Key],
                        $"{cast.Value.Name}の声（{scene.Value}）。ID をカンマで区切る。ID:秒 でその位置で止める。空なら無言");
            file.Save();
            return file;
        }

        internal void Say(Maid maid, RaceScene scene)
        {
            if (maid == null || (Time.time < quietUntil && scene <= current) || !settings.TryGetEntry<string>(
                maid.baseStatus.castActor?.castReplaceText ?? "", scene.ToString(), out var entry))
                return;
            var lines = Array.FindAll(Array.ConvertAll(entry.Value.Split(','), line => line.Trim()), line => line != "");
            if (lines.Length == 0)
                return;
            lastLines.TryGetValue(scene, out var last);
            var others = Array.FindAll(lines, line => line != last);
            if (others.Length > 0)
                lines = others;
            string picked = lines[UnityEngine.Random.Range(0, lines.Length)];
            var parts = picked.Split(':');
            float cut = 0f;
            if (parts.Length > 1 && !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out cut))
                Plugin.Log.LogWarning($"voices.cfg の秒数を読めないため最後まで再生します: {picked}");
            if (!GameMain.SoundManager.PlayVoice(maid, parts[0].Trim() + ".ogg"))
            {
                Plugin.Log.LogWarning($"voices.cfg のボイスを再生できません: {picked}");
                return;
            }
            lastLines[scene] = picked;
            speaker = maid;
            current = scene;
            cutAt = cut;
            quietUntil = Time.time + QuietSeconds +
                (cut > 0f ? cut : GameMain.SoundManager.voicePlayer.GetSourceLength(maid));
        }

        internal void Update()
        {
            if (cutAt <= 0f || GameMain.SoundManager.voicePlayer.GetPlayingTime(speaker) < cutAt)
                return;
            cutAt = 0f;
            GameMain.SoundManager.voicePlayer.GetPlayer(speaker).Stop(CutFadeSeconds);
        }
    }
}
