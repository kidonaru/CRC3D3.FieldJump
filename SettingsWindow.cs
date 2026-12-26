using System;
using System.Linq;
using BepInEx.Configuration;
using COM3D2.MotionTimelineEditor;
using CrcMove.Controller;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    public sealed partial class Plugin
    {
        private SettingsWindow settings;
        private WindowManager windows;
        private KeyBind toggleKey;

        private void Start()
        {
            const string defaultKey = "Alt+J";
            var shortcut = Config.Bind("Window", "ToggleKey", defaultKey,
                "設定の開閉キー。Ctrl・Shift・Alt と Unity の KeyCode 名を + でつなぎます。");
            toggleKey = new KeyBind(shortcut.Value);
            if (toggleKey.keyCode == KeyCode.None || !Enum.IsDefined(typeof(KeyCode), toggleKey.keyCode))
            {
                Logger.LogWarning($"開閉キーを読み取れないため {defaultKey} を使います。");
                toggleKey = new KeyBind(defaultKey);
            }

            MTEUtils.logOutput = (level, message, error) =>
            {
                if (level == MTEUtils.LogLevel.Error || level == MTEUtils.LogLevel.Exception)
                    Logger.LogError(message);
                else if (level == MTEUtils.LogLevel.Warning)
                    Logger.LogWarning(message);
                else
                    Logger.LogDebug(message);
            };
            windows = new WindowManager();
            settings = new SettingsWindow(Config, toggleKey.ToString(), windows.OnPluginDisable);
            windows.Init();
            windows.AddWindow(settings);
            windows.AddWindow(ComboBoxPopupWindow.instance);
        }

        private void Update()
        {
            RaceVoice.Update();
            if (toggleKey.GetKeyDown())
            {
                if (settings.isShowWnd)
                    settings.Close();
                else
                {
                    settings.isShowWnd = true;
                    settings.Voices.Reload();
                    windows.OnLoad();
                    windows.OnPluginEnable();
                }
            }
            if (settings.isShowWnd)
                windows.Update();
        }

        private void OnDisable() => settings?.Close();

        private sealed class SettingsWindow : DockableWindowBase
        {
            private readonly GUIView root = new GUIView();
            private readonly GUIView view = new GUIView();
            private readonly string[] tabTitles;
            private readonly Action[] drawTabs;
            private int selectedTab;
            private float tabScroll;
            private readonly UIScaleSliderRow scaleRow = new UIScaleSliderRow();
            private readonly ConfigEntry<float> scale;
            private readonly ConfigEntry<int> left, top, width, windowHeight;
            private readonly (string Label, ConfigEntry<KeyCode> Key, GUIComboBox<KeyCode> Combo)[] keys;
            private readonly string title;
            private readonly Action closed;
            private readonly ConfigFile config;
            private bool pendingSave;

            internal VoiceTab Voices { get; } = new VoiceTab();

            protected override int windowId => 815384;
            protected override string windowTitle => title;
            protected override int minWidth => Mathf.CeilToInt(350 * GUIScale.scale);
            protected override int minHeight => Mathf.CeilToInt(180 * GUIScale.scale);

            internal SettingsWindow(ConfigFile config, string shortcut, Action closed)
            {
                this.config = config;
                this.closed = closed;
                var tabs = new (string Title, Action Draw)[]
                {
                    ("フィールド", DrawField),
                    ("レース", DrawRace),
                    ("ボイス", () => Voices.Draw(view)),
                    ("操作キー", DrawKeys),
                    ("ウィンドウ", () => scaleRow.Draw(view, "表示倍率 (%)", 110, scale.Value, true))
                };
                tabTitles = tabs.Select(tab => tab.Title).ToArray();
                drawTabs = tabs.Select(tab => tab.Draw).ToArray();
                title = $"FieldJump  設定   [{shortcut}]";
                scale = config.Bind("Window", "UIScale", 1f, new ConfigDescription("設定画面の表示倍率",
                    new AcceptableValueRange<float>(UIScaleSetting.Min, UIScaleSetting.Max)));
                GUIScale.scale = scale.Value;
                left = config.Bind("Window", "X", -1, "ウィンドウの左端");
                top = config.Bind("Window", "Y", -1, "ウィンドウの上端");
                width = config.Bind("Window", "Width", 390, "ウィンドウの幅");
                windowHeight = config.Bind("Window", "Height", 300, "ウィンドウの高さ");

                var choices = Enum.GetValues(typeof(KeyCode)).Cast<KeyCode>().Distinct()
                    .OrderBy(k => k >= KeyCode.JoystickButton0).ThenBy(k => k.ToString()).ToList();
                keys = new[]
                {
                    ("ジャンプ", jumpKey), ("乗り降り", rideKey), ("同行メイドの乗降", passengerKey),
                    ("チェックポイントに戻る", returnToCheckpointKey),
                    ("難易度を下げる", previousDifficultyKey), ("難易度を上げる", nextDifficultyKey)
                }.Select(row => (row.Item1, row.Item2, new GUIComboBox<KeyCode>
                {
                    items = choices, getName = (key, _) => key.ToString(),
                    onSelected = (key, _) => row.Item2.Value = key,
                    showArrow = false, labelWidth = 150, contentSize = new Vector2(200, 280)
                })).ToArray();
            }

            protected override void LoadPlacement(out int x, out int y, out int w, out int h)
            {
                w = Mathf.Clamp(width.Value, minWidth, Screen.width);
                h = Mathf.Clamp(windowHeight.Value, minHeight, Screen.height);
                x = Mathf.Clamp(left.Value < 0 ? Screen.width - w - 30 : left.Value, 0, Screen.width - w);
                y = Mathf.Clamp(top.Value < 0 ? 80 : top.Value, 0, Screen.height - h);
            }

            protected override void StorePlacement(int x, int y, int w, int h)
            {
                left.Value = x;
                top.Value = y;
                width.Value = w;
                windowHeight.Value = h;
            }

            public override void Init()
            {
                base.Init();
                view.parent = root;
                InitViews();
            }

            protected override void OnSizeChanged(int w, int h) => InitViews();

            private void InitViews()
            {
                root.Init(localWindowRect);
                view.Init(contentRect);
            }

            public override void Close()
            {
                if (!isShowWnd)
                    return;
                scaleRow.Discard();
                base.Close();
                closed();
                FlushSave();
            }

            private void FlushSave()
            {
                Voices.Save();
                if (!pendingSave)
                    return;
                config.SaveOnConfigSet = true;
                pendingSave = false;
                config.Save();
            }

            public override void Update()
            {
                if (!Input.GetMouseButton(0))
                    FlushSave();
                if (GUIScale.scale != scale.Value)
                {
                    GUIScale.scale = scale.Value;
                    var rect = windowRect;
                    rect.width = Mathf.Max(rect.width, minWidth);
                    rect.height = Mathf.Max(rect.height, minHeight);
                    rect.x = Mathf.Clamp(rect.x, 0, Mathf.Max(0, Screen.width - rect.width));
                    windowRect = rect;
                }
                base.Update();
            }

            protected override void DrawContent()
            {
                if (Event.current.type == EventType.MouseDrag && config.SaveOnConfigSet)
                {
                    config.SaveOnConfigSet = false;
                    pendingSave = true;
                }
                if (scaleRow.TryCommit(scale.Value, out float newScale))
                    scale.Value = newScale;
                root.ResetLayout();
                view.ResetLayout();
                var tabs = view.GetDrawRect(-1, TabBarDrawer.TAB_HEIGHT);
                var e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 1 && tabs.Contains(e.mousePosition))
                    e.Use();
                TabBarDrawer.Draw(windowId, tabTitles, selectedTab, new TabBarDrawer.Geometry
                {
                    x = tabs.x, y = tabs.y, availableWidth = tabs.width, headerHeight = tabs.yMax
                }, ref tabScroll, (index, _) => SelectTab(index), SelectTab);
                view.NextElement(tabs);
                view.AddSpace(6);
                view.BeginScrollView(-1, view.viewRect.height - view.currentPos.y - 5, GUIView.AutoScrollViewRect, false, false);
                drawTabs[selectedTab]();
                view.EndScrollView();
                ComboBoxPopupWindow.instance.ProcessFocus(root, this);
            }

            private void SelectTab(int index)
            {
                selectedTab = index;
                view.scrollPosition = Vector2.zero;
                GUI.FocusControl(null);
                GUIUtility.keyboardControl = 0;
                ComboBoxPopupWindow.instance.Close();
            }

            private void DrawField()
            {
                Slider("ジャンプの高さ (m)", height);
                Slider("ワープ距離 (m)", warpDistance);
                Toggle("同行メイドの追従速度を調整", adjustFollow);
                Toggle("スカートの揺れを抑える", reduceSkirtSway);
                Toggle("壁で主人公が隠れたらカメラを近づける", avoidWalls);
            }

            private void DrawRace()
            {
                view.DrawLabel("キックボード・レースの難易度", -1, 22);
                var player = PlayerMoveController.Instance;
                if (player != null && player.TryGetComponent<Jump>(out var jump) && jump.Race != null)
                    view.DrawLabel($"難易度  {Difficulty.Level().Label}（レース中は変更できません）", -1, 22);
                else
                {
                    view.BeginHorizontal();
                    for (int i = 0; i < RaceDifficulties.Levels.Length; ++i)
                    {
                        var level = RaceDifficulties.Levels[i];
                        var difficulty = (RaceDifficulty)i;
                        view.DrawToggle($"{level.Label} {level.Kmh} km/h", Difficulty == difficulty, 104, 22,
                            _ => raceDifficulty.Value = difficulty);
                    }
                    view.EndLayout();
                }
                Toggle("モブと一般NPCを隠す（次のレースから）", hideMobs);
                Toggle("次のレースの前に遊び方を表示", showTutorial);
            }

            private void DrawKeys()
            {
                foreach (var row in keys)
                {
                    row.Combo.currentItem = row.Key.Value;
                    row.Combo.buttonSize = new Vector2(view.viewRect.width - 184, 22);
                    row.Combo.DrawButton(row.Label, view);
                    view.AddSpace(2);
                }
            }

            private void Toggle(string label, ConfigEntry<bool> entry)
            {
                view.DrawToggle(label, entry.Value, -1, 23, value => entry.Value = value, entry.Description.Description);
            }

            private void Slider(string label, ConfigEntry<float> entry)
            {
                var range = (AcceptableValueRange<float>)entry.Description.AcceptableValues;
                view.DrawSliderValue(new GUIView.SliderOption
                {
                    label = label, labelWidth = 110, width = -1, fieldType = FloatFieldType.F3,
                    min = range.MinValue, max = range.MaxValue, defaultValue = (float)entry.DefaultValue,
                    value = entry.Value, onChanged = value => entry.Value = value, tooltip = entry.Description.Description
                });
                view.AddSpace(4);
            }
        }
    }
}
