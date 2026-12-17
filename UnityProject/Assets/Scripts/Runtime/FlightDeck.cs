using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Mechatronka
{
    public sealed class FlightDeck
    {
        static readonly Color Ink = Foundry.Hex(0x06121c, .95f), Quiet = Foundry.Hex(0xa8bccb), White = Foundry.Hex(0xeaf5fa),
            Cyan = Foundry.Hex(0x83f4ec), Amber = Foundry.Hex(0xffbb77), Red = Foundry.Hex(0xff927d), Line = Foundry.Hex(0x284752);
        static readonly Vector2 Design = new(1600, 900);
        readonly Canvas canvas;
        readonly CanvasScaler scaler;
        readonly Camera camera;
        readonly Font font;
        readonly RectTransform field;
        readonly RectTransform overlay;
        readonly Transform gameplay;
        readonly Text baseLabel, waveLabel, scoreLabel, cellLabel, reloadLabel, reading, closureTitle, closureBody, closureHint, primaryLabel;
        readonly RectTransform baseBar, cellBar, sight;
        readonly RectTransform[] dots = new RectTransform[4];
        readonly Text[] marks = new Text[4];
        readonly Image[] clamps = new Image[4];
        readonly GameObject menuIntro, menuHelp, menuSound;
        readonly Text menuVrHint, soundVrHint;
        readonly Slider volumeSlider;
        readonly Soundscape sound;
        bool vr;
        Action accept;

        public bool ShowingHelp => menuHelp && menuHelp.activeSelf;
        public bool ShowingSoundSettings => menuSound && menuSound.activeSelf;

        public FlightDeck(Camera view, bool menu, Action begin, Action back, Action quit, Soundscape sound)
        {
            camera = view;
            this.sound = sound;
            font = Resources.Load<Font>("Visuals/Exo2") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvas = new GameObject("Flight deck canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Design;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var events = new GameObject("Desktop UI events", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            field = Group(canvas.transform, "Surface", new Vector2(.5f, .5f), Vector2.zero, Design);
            if (menu)
            {
                var intro = Group(field, "Start menu", new Vector2(.5f, .5f), Vector2.zero, Design);
                menuIntro = intro.gameObject;
                var cover = Panel(intro, "Legible background", new(0, .5f), new(273, 0), new(546, 900), Ink);
                Panel(cover, "Trim", new(1, .5f), Vector2.zero, new(2, 900), Line);
                Panel(intro, "Brand strip", new(0, 1), new(83, -91), new(68, 4), Cyan);
                Label(intro, "МЕХА-\nТРОНКА", 96, new(0, 1), new(278, -274), new(456, 220), White, bold: true);
                Label(intro, "БЕРЕГОВАЯ СТАНЦИЯ", 30, new(0, 1), new(273, -430), new(447, 37), White, bold: true);
                Label(intro, "Испытайте импульсную установку.\nЗащитите станцию от пяти волн дронов.", 25,
                    new(0, 1), new(270, -497), new(443, 85), Quiet);
                ButtonAt(intro, "НАЧАТЬ ОПЕРАЦИЮ  ›", new(0, 1), new(257, -602), new(410, 65), begin, true, out _);
                ButtonAt(intro, "УПРАВЛЕНИЕ", new(0, 1), new(257, -674), new(410, 51), ToggleHelp, false, out _);
                ButtonAt(intro, "НАСТРОЙКИ", new(0, 1), new(257, -733), new(410, 51), ToggleSoundSettings, false, out _);
                ButtonAt(intro, "ВЫХОД", new(0, 1), new(257, -791), new(410, 46), quit, false, out _);
                menuVrHint = Label(intro, "КУРОК  СТАРТ     •     A  НАСТРОЙКИ     •     B  УПРАВЛЕНИЕ", 16,
                    new(0, 1), new(257, -847), new(410, 40), Quiet, TextAnchor.MiddleCenter);
                menuVrHint.gameObject.SetActive(false);
                int best = PlayerPrefs.GetInt("Mechatronka.best", 0);
                if (best > 0) Label(intro, $"РЕКОРД  {best:N0}", 19,
                    new(1, 0), new(-191, 47), new(335, 37), White, TextAnchor.MiddleRight, true);

                var help = Panel(field, "Control panel", new(0, .5f), new(304, 0), new(608, 900), Ink);
                menuHelp = help.gameObject;
                Panel(help, "Help trim", new(1, .5f), Vector2.zero, new(2, 900), Line);
                Label(help, "УПРАВЛЕНИЕ", 44, new(.5f, 1), new(0, -114), new(510, 81), White, bold: true);
                Label(help, "МЫШЬ И КЛАВИАТУРА", 25, new(.5f, 1), new(0, -219), new(510, 33), Cyan, bold: true);
                Label(help, "Мышь   Наведение\nЛКМ   Импульс\nR   Перезарядка\nTab   Поворот взгляда к ближайшей угрозе\nEsc   Пауза  •  Enter   Подтвердить", 25,
                    new(.5f, 1), new(0, -333), new(510, 173), Quiet);
                Label(help, "КОНТРОЛЛЕР", 25, new(.5f, 1), new(0, -485), new(510, 36), Cyan, bold: true);
                Label(help, "Правый контроллер   Наведение\nКурок   Импульс / подтвердить\nОсновная кнопка   Перезарядка\nВторая кнопка   Пауза\nХват   Центрирование азимута",
                    25, new(.5f, 1), new(0, -599), new(510, 172), Quiet);
                ButtonAt(help, "‹  НАЗАД", new(.5f, 0), new(0, 106), new(508, 62), back, false, out _);
                menuHelp.SetActive(false);

                var settings = Panel(field, "Sound settings", new(.5f, .5f), Vector2.zero, new(620, 480), Ink);
                menuSound = settings.gameObject;
                Panel(settings, "Trim", new(.5f, 1), Vector2.zero, new(620, 3), Cyan);
                Label(settings, "НАСТРОЙКИ", 43, new(.5f, 1), new(0, -70), new(520, 66), White, bold: true);
                Label(settings, "ОБЩАЯ ГРОМКОСТЬ", 24, new(.5f, 1), new(0, -155), new(520, 44), Cyan, bold: true);
                var level = Label(settings, "", 26, new(.5f, 1), new(215, -155), new(90, 44), White, TextAnchor.MiddleRight, true);
                volumeSlider = CreateVolumeSlider(settings);
                volumeSlider.SetValueWithoutNotify(Mathf.RoundToInt(sound.Volume * 100));
                level.text = $"{volumeSlider.value:0}%";
                volumeSlider.onValueChanged.AddListener(value =>
                {
                    sound.SetVolume(value / 100);
                    level.text = $"{value:0}%";
                });
                ButtonAt(settings, "ПРОВЕРИТЬ ЗВУК", new(.5f, .5f), new(0, -42), new(520, 59), sound.TestVolume, true, out _);
                ButtonAt(settings, "‹  НАЗАД", new(.5f, .5f), new(0, -116), new(520, 56), ToggleSoundSettings, false, out _);
                soundVrHint = Label(settings, "СТИК  ‹ ›  ГРОМКОСТЬ     •     КУРОК  ПРОВЕРКА     •     A / B  НАЗАД",
                    17, new(.5f, 0), new(0, 46), new(540, 56), Quiet, TextAnchor.MiddleCenter);
                soundVrHint.gameObject.SetActive(false);
                menuSound.SetActive(false);
                return;
            }

            gameplay = Group(field, "Instrument layer", new(.5f, .5f), Vector2.zero, Design);
            RectTransform station = Tile(gameplay, new(0, 1), new(221, -78), new(375, 98), "СОСТОЯНИЕ СТАНЦИИ");
            baseLabel = Label(station, "", 33, new(.5f, .5f), new(0, -3), new(324, 45), White, bold: true);
            baseBar = Bar(station, new(0, 0), new(26, 16), new(323, 5), Cyan);
            RectTransform progress = Panel(gameplay, "Wave status", new(.5f, 1), new(0, -64), new(398, 68), Ink);
            waveLabel = Label(progress, "", 27, new(.5f, .5f), Vector2.zero, new(353, 38), White, TextAnchor.MiddleCenter, true);
            RectTransform score = Tile(gameplay, new(1, 1), new(-205, -78), new(340, 98), "ОЧКИ  /  ПЕРЕХВАТЫ");
            scoreLabel = Label(score, "", 31, new(.5f, .5f), new(0, -12), new(292, 48), White, bold: true);
            RectTransform cell = Tile(gameplay, new(1, 0), new(-207, 97), new(345, 130), "ИМПУЛЬСНЫЕ ЯЧЕЙКИ");
            cellLabel = Label(cell, "", 38, new(.5f, .5f), new(0, -4), new(296, 50), White, bold: true);
            reloadLabel = Label(cell, "", 18, new(.5f, 0), new(0, 24), new(296, 24), Quiet);
            cellBar = Bar(cell, new(0, 0), new(25, 45), new(295, 5), Cyan);
            RectTransform rad = Tile(gameplay, new(0, 0), new(132, 127), new(192, 186), "КОНТАКТЫ");
            var grid = Panel(rad, "Radar boundary", new(.5f, 0), new(0, 78), new(144, 120), Foundry.Hex(0x10252d));
            Panel(grid, "East west", new(.5f, .5f), Vector2.zero, new(144, 1), Line);
            Panel(grid, "North south", new(.5f, .5f), Vector2.zero, new(1, 120), Line);
            Panel(grid, "Origin", new(.5f, .5f), Vector2.zero, new(7, 7), Cyan).localEulerAngles = new(0, 0, 45);
            for (int i = 0; i < dots.Length; i++)
            {
                dots[i] = Panel(grid, "Contact", new(.5f, .5f), Vector2.zero, new(7, 7), Amber);
                dots[i].localEulerAngles = new(0, 0, 45);
                marks[i] = Label(gameplay, "", 19, new(.5f, .5f), Vector2.zero, new(248, 31), Amber, TextAnchor.MiddleCenter, true);
            }
            reading = Label(gameplay, "", 23, new(.5f, 0), new(0, 81), new(695, 40), Cyan, TextAnchor.MiddleCenter, true);
            sight = Group(gameplay, "Impulse reticle", new(.5f, .5f), Vector2.zero, new(70, 70));
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90;
                var offset = Quaternion.Euler(0, 0, angle) * new Vector3(0, 23, 0);
                var tick = Panel(sight, "Sight tick", new(.5f, .5f), offset, new(2.5f, 10.5f), Cyan);
                tick.localEulerAngles = new(0, 0, angle);
                clamps[i] = tick.GetComponent<Image>();
            }
            Panel(sight, "Center point", new(.5f, .5f), Vector2.zero, new(5, 5), Cyan);

            overlay = Panel(field, "Mission overlay", new(.5f, .5f), Vector2.zero, Design, Foundry.Hex(0x02090d, .68f));
            var modal = Panel(overlay, "Mission card", new(.5f, .5f), Vector2.zero, new(780, 518), Ink);
            Panel(modal, "Status strip", new(.5f, 1), Vector2.zero, new(780, 3), Cyan);
            closureTitle = Label(modal, "", 46, new(.5f, 1), new(0, -104), new(665, 105), White, TextAnchor.MiddleCenter, true);
            closureBody = Label(modal, "", 29, new(.5f, .5f), new(0, 15), new(645, 191), Quiet, TextAnchor.MiddleCenter);
            closureHint = Label(modal, "", 19, new(.5f, 0), new(0, 51), new(670, 35), Quiet, TextAnchor.MiddleCenter);
            ButtonAt(modal, "", new(.5f, 0), new(-89, 111), new(310, 65), () => accept?.Invoke(), true, out var primary);
            primaryLabel = primary;
            ButtonAt(modal, "В МЕНЮ", new(.5f, 0), new(174, 111), new(182, 65), back, false, out _);
        }

        public void Mode(bool isVr)
        {
            if (isVr == vr) return;
            vr = isVr;
            if (menuVrHint) menuVrHint.gameObject.SetActive(vr);
            if (soundVrHint) soundVrHint.gameObject.SetActive(vr);
            var rect = (RectTransform)canvas.transform;
            if (vr)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                scaler.enabled = false;
                rect.SetParent(camera.transform, false);
                rect.SetLocalPositionAndRotation(Vector3.forward * 2.56f, Quaternion.identity);
                rect.sizeDelta = Design;
                rect.localScale = Vector3.one * .00162f;
            }
            else
            {
                rect.SetParent(null, false);
                rect.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                rect.localScale = Vector3.one;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
                scaler.enabled = true;
            }
        }

        public void ToggleHelp()
        {
            if (!menuHelp) return;
            ShowMenu(ShowingHelp ? menuIntro : menuHelp);
        }

        public void ToggleSoundSettings() => ShowMenu(ShowingSoundSettings ? menuIntro : menuSound);

        public void ChangeVolume(int steps) => volumeSlider.value += steps * 10;

        void ShowMenu(GameObject page)
        {
            if (ShowingSoundSettings) sound.SaveVolume();
            menuIntro.SetActive(page == menuIntro);
            menuHelp.SetActive(page == menuHelp);
            menuSound.SetActive(page == menuSound);
        }

        Slider CreateVolumeSlider(Transform parent)
        {
            var control = Panel(parent, "Volume slider", new(.5f, 1), new(0, -206), new(520, 42), Color.clear);
            control.GetComponent<Image>().raycastTarget = true;
            Panel(control, "Track", new(.5f, .5f), Vector2.zero, new(520, 8), Line);
            var extent = Group(control, "Slider travel", new(.5f, .5f), Vector2.zero, new(494, 42));
            var fill = Panel(extent, "Level", new(0, .5f), Vector2.zero, new(0, 8), Cyan);
            var handle = Panel(extent, "Handle", new(.5f, .5f), Vector2.zero, new(26, 34), White);
            var slider = control.gameObject.AddComponent<Slider>();
            slider.maxValue = 100;
            slider.wholeNumbers = true;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            return slider;
        }

        public void Status(Mission mission, Capacitor capacitor, Emitter emitter, IReadOnlyList<Drone> drones, bool practiceCleared,
            bool aimReady, float lastHit, bool paused, Action mainAction, bool trackingLost)
        {
            baseLabel.text = $"{mission.Base}%";
            baseLabel.color = mission.Base < 36 ? Red : White;
            baseBar.localScale = new Vector3(Mathf.Max(.001f, mission.Base / 100f), 1, 1);
            baseBar.GetComponent<Image>().color = mission.Base < 36 ? Red : Cyan;
            scoreLabel.text = $"{mission.Score:N0}   /   {mission.Kills:D2}";
            waveLabel.text = mission.Phase == Phase.Tutorial ? "УЧЕБНЫЙ РЕЖИМ"
                : $"ВОЛНА {mission.Wave} / {Mission.WaveCount}     •     ЦЕЛИ {mission.Remaining:D2}";
            cellLabel.text = $"{capacitor.Cells:D2}   /   {Capacitor.Capacity:D2}";
            float charge = capacitor.Charging;
            cellBar.localScale = new Vector3(Mathf.Max(.001f, charge > 0 ? 1 - charge / Capacitor.ChargeTime
                : (float)capacitor.Cells / Capacitor.Capacity), 1, 1);
            reloadLabel.text = charge > 0 ? $"ЗАРЯДКА  {charge:F1} С" : vr ? "ОСН. КНОПКА  •  ЗАРЯДКА" : "R   ПЕРЕЗАРЯДКА";
            reading.text = mission.Phase switch {
                Phase.Tutorial when practiceCleared => vr ? "ЦЕЛЬ ОТКЛЮЧЕНА  •  КУРОК — ПРОДОЛЖИТЬ" : "ЦЕЛЬ ОТКЛЮЧЕНА  •  ENTER — НАЧАТЬ",
                Phase.Tutorial => vr ? "НАВЕДИТЕ КОНТРОЛЛЕР И НАЖМИТЕ КУРОК" : "МЫШЬ — НАВЕДЕНИЕ  •  ЛКМ — ИМПУЛЬС  •  ENTER — ПРОПУСТИТЬ",
                Phase.Countdown => $"ДО НАЧАЛА ВОЛНЫ  {Mathf.CeilToInt(mission.Countdown)}",
                Phase.Wave when lastHit > 0 => "ПОПАДАНИЕ",
                _ => ""
            };
            var point = camera.WorldToViewportPoint(emitter.SightPoint);
            sight.gameObject.SetActive(!vr && point.z > 0 && point.x is > .015f and < .985f && point.y is > .019f and < .981f);
            if (sight.gameObject.activeSelf)
            {
                sight.anchoredPosition = ViewPoint(point);
                foreach (var mark in clamps) mark.color = lastHit > 0 ? Amber : aimReady ? Cyan : Quiet;
            }
            for (int i = 0; i < dots.Length; i++)
            {
                bool exists = i < drones.Count;
                dots[i].gameObject.SetActive(exists);
                marks[i].gameObject.SetActive(false);
                if (!exists) continue;
                var drone = drones[i];
                Vector3 delta = drone.Position - camera.transform.position;
                delta = Quaternion.Euler(0, -camera.transform.eulerAngles.y, 0) * delta;
                dots[i].anchoredPosition = new Vector2(delta.x, delta.z) * .405f;
                Vector3 onScreen = camera.WorldToViewportPoint(drone.Position);
                if (vr || onScreen.z <= 0 || onScreen.x is < .065f or > .935f || onScreen.y is < .17f or > .90f) continue;
                marks[i].gameObject.SetActive(true);
                marks[i].rectTransform.anchoredPosition = ViewPoint(onScreen) + Vector2.up * 36;
                marks[i].text = $"{drone.Callsign}   {drone.Integrity}/{drone.MaxIntegrity}   {delta.magnitude:F0} М";
            }

            bool done = mission.Phase is Phase.Victory or Phase.Defeat;
            bool report = mission.Phase == Phase.Report;
            overlay.gameObject.SetActive(paused || report || done);
            if (!overlay.gameObject.activeSelf) return;
            accept = mainAction;
            closureTitle.text = paused ? "ПАУЗА" : report ? $"ВОЛНА {mission.Wave} ЗАВЕРШЕНА"
                : mission.Phase == Phase.Victory ? "СТАНЦИЯ ЗАЩИЩЕНА" : "СТАНЦИЯ ПОТЕРЯНА";
            closureBody.text = paused
                ? (trackingLost ? "Потерян трекинг. Проверьте шлем и правый контроллер."
                    : "Операция приостановлена.\nПродолжите с прежнего места.")
                : report ? $"Перехватов  {mission.WaveKills}     Прорывов  {mission.WaveBreaches}\nСостояние станции  {mission.Base}%     Счёт  {mission.Score:N0}"
                : $"ИТОГОВЫЙ СЧЁТ  {mission.Score:N0}\nПерехватов  {mission.Kills}     Точность  {mission.Accuracy:F1}%\nИмпульсов  {mission.Shots}     Время  {Mathf.FloorToInt(mission.Time / 60):00}:{Mathf.FloorToInt(mission.Time % 60):00}\nСостояние станции  {mission.Base}%";
            primaryLabel.text = paused ? "ПРОДОЛЖИТЬ  ›" : report ? "СЛЕДУЮЩАЯ ВОЛНА  ›" : "ПОВТОРИТЬ  ›";
            closureHint.text = trackingLost ? "ОТПУСТИТЕ КНОПКИ ПОСЛЕ ВОССТАНОВЛЕНИЯ ТРЕКИНГА"
                : vr ? "КУРОК   ВЫБРАТЬ     •     ОСН. КНОПКА   В МЕНЮ" : "ENTER   ВЫБРАТЬ     •     ESC   ПАУЗА";
        }

        Vector2 ViewPoint(Vector3 point) => new((point.x - .5f) * Design.x, (point.y - .5f) * Design.y);

        RectTransform Tile(Transform parent, Vector2 anchor, Vector2 at, Vector2 size, string name)
        {
            var plate = Panel(parent, name, anchor, at, size, Ink);
            Panel(plate, "Top rule", new(.5f, 1), Vector2.zero, new(size.x, 2), Line);
            Label(plate, name, 18, new(.5f, 1), new(0, -23), new(size.x - 47, 32), Cyan, bold: true);
            return plate;
        }

        RectTransform Bar(Transform parent, Vector2 anchor, Vector2 at, Vector2 size, Color color)
        {
            var mantle = Panel(parent, "Gauge track", anchor, at + Vector2.right * size.x / 2, size, Line);
            var part = Panel(mantle, "Gauge fill", new(0, .5f), Vector2.zero, size, color);
            part.pivot = new Vector2(0, .5f);
            part.anchoredPosition = Vector2.zero;
            return part;
        }

        Button ButtonAt(Transform parent, string label, Vector2 anchor, Vector2 at, Vector2 size, Action action, bool main, out Text caption)
        {
            var color = main ? Cyan : Foundry.Hex(0x18303c);
            var plate = Panel(parent, label, anchor, at, size, color);
            var image = plate.GetComponent<Image>();
            image.raycastTarget = true;
            var button = plate.gameObject.AddComponent<Button>();
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = Color.white;
            colors.highlightedColor = Foundry.Hex(0xd6ffff);
            colors.pressedColor = Foundry.Hex(0x96bbbb);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;
            button.targetGraphic = image;
            button.onClick.AddListener(() => action());
            caption = Label(plate, label, main ? 23 : 21, new(.5f, .5f), Vector2.zero, size, main ? Ink : White, TextAnchor.MiddleCenter, true);
            return button;
        }

        Text Label(Transform parent, string copy, int size, Vector2 anchor, Vector2 at, Vector2 bounds, Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false)
        {
            var rect = Group(parent, copy, anchor, at, bounds);
            var text = rect.gameObject.AddComponent<Text>();
            text.text = copy;
            text.font = font;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.color = color;
            text.alignment = alignment;
            text.lineSpacing = 1.13f;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, Color color)
        {
            var rect = Group(parent, name, anchor, at, size);
            var graphic = rect.gameObject.AddComponent<Image>();
            graphic.color = color;
            graphic.raycastTarget = false;
            return rect;
        }

        static RectTransform Group(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = at;
            return rect;
        }
    }
}
