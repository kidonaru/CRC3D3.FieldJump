using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using COM3D2.MotionTimelineEditor;
using CrcMove.Controller;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class VoiceTab
    {
        private const float UnknownLengthMax = 5f;
        private readonly GUIComboBox<string> cast;
        private readonly GUIComboBox<RaceScene> scene;
        private readonly List<Row> rows = new List<Row>();
        private Maid speaker;
        private string failedId;
        private bool edited;

        private sealed class Row
        {
            internal string Id = "";
            internal float Cut, Length;
        }

        private ConfigEntry<string> Entry =>
            (ConfigEntry<string>)RaceVoice.Settings[cast.currentItem, scene.currentItem.ToString()];

        internal VoiceTab()
        {
            cast = new GUIComboBox<string>
            {
                items = RaceVoice.Defaults.Keys.ToList(), getName = (key, _) => CastName(key),
                onSelected = (_, __) => ReadRows(), labelWidth = 90, contentSize = new Vector2(200, 280)
            };
            scene = new GUIComboBox<RaceScene>
            {
                items = RaceVoice.Labels.Keys.ToList(), getName = (key, _) => RaceVoice.Labels[key],
                onSelected = (_, __) => ReadRows(), labelWidth = 90, contentSize = new Vector2(220, 280)
            };
        }

        internal void Reload()
        {
            RaceVoice.LoadSettings();
            ReadRows();
        }

        internal void Save()
        {
            if (!edited)
                return;
            edited = false;
            RaceVoice.Settings.Save();
        }

        private void ReadRows()
        {
            failedId = null;
            rows.Clear();
            foreach (string line in RaceVoice.Split(Entry.Value))
            {
                var (id, cut) = RaceVoice.Parse(line);
                rows.Add(new Row { Id = id, Cut = cut });
            }
        }

        private void WriteRows()
        {
            Entry.Value = string.Join(", ", rows.Where(row => row.Id != "").Select(row =>
                row.Cut > 0f ? row.Id + ":" + row.Cut.ToString("0.###", CultureInfo.InvariantCulture) : row.Id));
            edited = true;
        }

        private static Maid FindMaid(string key) => GameMain.CharacterManager.allCharaList.Find(maid =>
            maid != null && !maid.boMAN && maid.baseStatus.castActor?.castReplaceText == key);

        private static string CastName(string key)
        {
            var maid = FindMaid(key);
            return maid == null ? key : $"{maid.status.lastName} {maid.status.firstName}";
        }

        private void Play(Row row)
        {
            speaker = FindMaid(cast.currentItem);
            failedId = RaceVoice.Play(speaker, row.Id, row.Cut, out _) ? null : row.Id;
            if (failedId == null)
                row.Length = GameMain.SoundManager.voicePlayer.GetSourceLength(speaker);
        }

        private string Status()
        {
            if (failedId != null)
                return $"再生できません: {failedId}";
            var player = GameMain.SoundManager.voicePlayer.GetPlayer(speaker);
            return player.isPlaying ? $"再生中  {player.time:F2} / {player.source.clip.length:F2} 秒" : "停止中";
        }

        internal void Draw(GUIView view)
        {
            cast.buttonSize = scene.buttonSize = new Vector2(view.viewRect.width - 164, 20);
            cast.DrawButton("キャラクター", view);
            var player = PlayerMoveController.Instance;
            Jump jump = null;
            var maid = player != null && player.TryGetComponent(out jump) ? FindMaid(cast.currentItem) : null;
            if (view.DrawButton("同行メイドにする", 180, 22, maid != null && jump.CanChangeCompanion(player, maid),
                tooltip: "同行メイドを選んだキャラクターに替える。二人乗り中は後席に乗せる"))
                jump.ChangeCompanion(maid);
            scene.DrawButton("場面", view);
            view.DrawLabel(Status(), -1, 22);

            Row removed = null;
            foreach (var row in rows)
            {
                view.BeginHorizontal();
                if (view.DrawButton("再生", 50, 20, row.Id != ""))
                    Play(row);
                view.DrawTextField("ID", 20, row.Id, 180, 20, text =>
                {
                    row.Id = text.Split(',', ':')[0].Trim();
                    row.Length = 0f;
                    WriteRows();
                });
                if (view.DrawButton("削除", 50, 20))
                    removed = row;
                view.EndLayout();
                view.DrawSliderValue(new GUIView.SliderOption
                {
                    label = "切る位置 (秒)", labelWidth = 90, width = -1, fieldType = FloatFieldType.F3, snapStep = .01f,
                    max = Mathf.Max(row.Length > 0f ? row.Length : UnknownLengthMax, row.Cut), value = row.Cut,
                    onChanged = value =>
                    {
                        row.Cut = value;
                        WriteRows();
                    },
                    tooltip = "この位置から声を消す。0 なら最後まで再生する"
                });
                view.AddSpace(6);
            }
            if (removed != null)
            {
                rows.Remove(removed);
                WriteRows();
            }

            view.BeginHorizontal();
            if (view.DrawButton("声を追加", 90, 22))
                rows.Add(new Row());
            if (view.DrawButton("既定値に戻す", 110, 22))
            {
                Entry.Value = (string)Entry.DefaultValue;
                edited = true;
                ReadRows();
            }
            view.EndLayout();
        }
    }
}
