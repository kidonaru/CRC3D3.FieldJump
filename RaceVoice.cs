using System;
using System.Collections.Generic;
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
        private static readonly Dictionary<string, Dictionary<RaceScene, string[]>> Lines =
            new Dictionary<string, Dictionary<RaceScene, string[]>>
            {
                ["a3"] = new Dictionary<RaceScene, string[]>
                {
                    [RaceScene.Drift] = new[] { "C01_09175", "C01_09181" },
                    [RaceScene.Passed] = new[] { "C01_09107", "C01_09108" },
                    [RaceScene.Overtaken] = new[] { "C01_09264", "C01_09269" },
                    [RaceScene.Bump] = new[] { "C01_09104", "C01_09105" },
                    [RaceScene.Recover] = new[] { "C01_09163", "C01_09282" },
                    [RaceScene.Start] = new[] { "C01_09101", "C01_09186", "C01_09283" },
                    [RaceScene.Jump] = new[] { "C01_09165", "C01_09194", "C01_12473", "C01_12474" },
                    [RaceScene.Win] = new[] { "C01_09111", "C01_09113", "C01_09796_R", "C01_09816" },
                    [RaceScene.Lose] = new[] { "C01_09243", "C01_09276", "C01_09816" }
                },
                ["b3"] = new Dictionary<RaceScene, string[]>
                {
                    [RaceScene.Drift] = new[] { "C02_08465", "C02_08481" },
                    [RaceScene.Passed] = new[] { "C02_08445", "C02_08446" },
                    [RaceScene.Overtaken] = new[] { "C02_08570", "C02_08575" },
                    [RaceScene.Bump] = new[] { "C02_08441" },
                    [RaceScene.Recover] = new[] { "C02_08469", "C02_08526", "C02_08588" },
                    [RaceScene.Start] = new[] { "C02_08438", "C02_08440", "C02_08447", "C02_08589" },
                    [RaceScene.Jump] = new[] { "C02_08471", "C02_08500", "C02_09152" },
                    [RaceScene.Win] = new[] { "C02_08448", "C02_08450", "C02_09142", "C02_09162" },
                    [RaceScene.Lose] = new[] { "C02_08443", "C02_08582", "C02_09162" }
                },
                ["c3"] = new Dictionary<RaceScene, string[]>
                {
                    [RaceScene.Drift] = new[] { "C03_08267", "C03_08354" },
                    [RaceScene.Passed] = new[] { "C03_08230", "C03_08231" },
                    [RaceScene.Overtaken] = new[] { "C03_08360", "C03_08361" },
                    [RaceScene.Bump] = new[] { "C03_08226", "C03_08362" },
                    [RaceScene.Recover] = new[] { "C03_08255", "C03_08260" },
                    [RaceScene.Start] = new[] { "C03_08225", "C03_08373", "C03_08392" },
                    [RaceScene.Jump] = new[] { "C03_08286", "C03_08939", "C03_11109" },
                    [RaceScene.Win] = new[] { "C03_08235", "C03_08284", "C03_08949" },
                    [RaceScene.Lose] = new[] { "C03_08228", "C03_08368", "C03_08949" }
                },
                ["d3"] = new Dictionary<RaceScene, string[]>
                {
                    [RaceScene.Drift] = new[] { "C04_08620", "C04_08626" },
                    [RaceScene.Passed] = new[] { "C04_08574", "C04_08575" },
                    [RaceScene.Overtaken] = new[] { "C04_08572", "C04_08700" },
                    [RaceScene.Bump] = new[] { "C04_08571" },
                    [RaceScene.Recover] = new[] { "C04_08599", "C04_08656" },
                    [RaceScene.Start] = new[] { "C04_08719", "C04_08720" },
                    [RaceScene.Jump] = new[] { "C04_08601", "C04_08630", "C04_11801" },
                    [RaceScene.Win] = new[] { "C04_08578", "C04_08580", "C04_09595" },
                    [RaceScene.Lose] = new[] { "C04_08573", "C04_08679", "C04_09595" }
                }
            };
        private static readonly Dictionary<RaceScene, string> lastLines = new Dictionary<RaceScene, string>();
        private RaceScene current;
        private float quietUntil;

        internal void Say(Maid maid, RaceScene scene)
        {
            if (maid == null || (Time.time < quietUntil && scene <= current) ||
                !Lines.TryGetValue(maid.baseStatus.castActor?.castReplaceText ?? "", out var scenes))
                return;
            var lines = scenes[scene];
            if (lines.Length > 1 && lastLines.TryGetValue(scene, out var last))
                lines = Array.FindAll(lines, line => line != last);
            string id = lines[UnityEngine.Random.Range(0, lines.Length)];
            if (!GameMain.SoundManager.PlayVoice(maid, id + ".ogg"))
                return;
            lastLines[scene] = id;
            current = scene;
            quietUntil = Time.time + GameMain.SoundManager.voicePlayer.GetSourceLength(maid) + QuietSeconds;
        }
    }
}
