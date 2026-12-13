using System;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// Página "Opções" (sensibilidade, inverter Y, dica de interação, modo de arrastar/agachar, botão Controles) e as subpáginas
    /// "Áudio" (volume geral, música, ambiente, efeitos, vozes e interface) e "Jogo e acessibilidade" (dificuldade, indicadores, efeitos suaves, dicas na tela). Usada no menu de pausa e no menu principal; tudo passa pelo GameSettings,
    /// que persiste sozinho.
    /// </summary>
    public class SettingsPanel
    {
        readonly RectTransform pageRoot;
        readonly Action onBack, onControls;

        public Selectable FirstSelectable { get; private set; }
        const int PageMain = 0, PageAudio = 1, PageGame = 2;
        int page;
        int perfilEditado;                 // qual jogador (0 = J1) as linhas "Perfil do jogador" estão editando

        /// <param name="onControls">Se informado, mostra o botão "Controles" ao lado de "Voltar" (pausa e menu principal usam).</param>
        public SettingsPanel(RectTransform pageRoot, Action onBack, Action onControls = null)
        {
            this.pageRoot = pageRoot;
            this.onBack = onBack;
            this.onControls = onControls;
            VerticalLayoutGroup col = UIFactory.VerticalColumn(pageRoot, 6);
            col.padding = new RectOffset(20, 20, 6, 0);
            Refresh();
        }

        /// <summary>Recria as linhas com os valores atuais (chame ao abrir a página: outro menu pode ter mudado as opções). Abre sempre na página principal.</summary>
        public void Refresh()
        {
            page = PageMain;
            Build();
        }

        /// <summary>Troca entre a página principal, a de áudio e a de jogo/acessibilidade sem sair do painel, devolvendo o foco do controle à primeira opção.</summary>
        void SwitchPage(int newPage)
        {
            page = newPage;
            Build();
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null && FirstSelectable != null) es.SetSelectedGameObject(FirstSelectable.gameObject);
        }

        void Build()
        {
            for (int i = pageRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = pageRoot.GetChild(i);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }

            if (page == PageAudio)
            {
                BuildAudioPage();
                return;
            }
            if (page == PageGame)
            {
                BuildGamePage();
                return;
            }

            FirstSelectable = AddSliderRow(pageRoot, UIText.MouseSensitivity, 0.02f, 0.5f, "0.00",
                delegate { return GameSettings.MouseSensitivity; }, delegate (float v) { GameSettings.MouseSensitivity = v; });
            AddSliderRow(pageRoot, UIText.GamepadSensitivity, 40f, 400f, "0",
                delegate { return GameSettings.GamepadSensitivity; }, delegate (float v) { GameSettings.GamepadSensitivity = v; });
            AddCycleRow(pageRoot, UIText.InvertY,
                delegate { return GameSettings.InvertY ? UIText.On : UIText.Off; },
                delegate { GameSettings.InvertY = !GameSettings.InvertY; });
            AddCycleRow(pageRoot, UIText.PromptStyle,
                delegate { return GameSettings.PromptStyle == PromptMode.ButtonPrompt ? UIText.PromptButton : UIText.PromptIcon; },
                delegate
                {
                    GameSettings.PromptStyle = GameSettings.PromptStyle == PromptMode.ButtonPrompt
                        ? PromptMode.ActionIcon : PromptMode.ButtonPrompt;
                });
            AddCycleRow(pageRoot, UIText.GrabMode,
                delegate { return GameSettings.GrabMode == HoldMode.Hold ? UIText.ModeHold : UIText.ModeToggle; },
                delegate { GameSettings.GrabMode = GameSettings.GrabMode == HoldMode.Hold ? HoldMode.Toggle : HoldMode.Hold; });
            AddCycleRow(pageRoot, UIText.CrouchMode,
                delegate { return GameSettings.CrouchMode == HoldMode.Hold ? UIText.ModeHold : UIText.ModeToggle; },
                delegate { GameSettings.CrouchMode = GameSettings.CrouchMode == HoldMode.Hold ? HoldMode.Toggle : HoldMode.Hold; });

            AddCycleRow(pageRoot, UIText.SprintMode,
                delegate { return GameSettings.SprintMode == HoldMode.Hold ? UIText.ModeHold : UIText.ModeToggle; },
                delegate { GameSettings.SprintMode = GameSettings.SprintMode == HoldMode.Hold ? HoldMode.Toggle : HoldMode.Hold; });
            AddCycleRow(pageRoot, UIText.AimMode,
                delegate { return GameSettings.AimMode == HoldMode.Hold ? UIText.ModeHold : UIText.ModeToggle; },
                delegate { GameSettings.AimMode = GameSettings.AimMode == HoldMode.Hold ? HoldMode.Toggle : HoldMode.Hold; });

            AddCycleRow(pageRoot, UIText.AudioSection,
                delegate { return UIText.OpenAudio; },
                delegate { SwitchPage(PageAudio); });

            AddCycleRow(pageRoot, UIText.GameSection,
                delegate { return UIText.OpenAudio; },
                delegate { SwitchPage(PageGame); });

            RectTransform buttons = UIFactory.NewRect("Buttons", pageRoot);
            UIFactory.SetLayout(buttons.gameObject, -1f, 64f);
            HorizontalLayoutGroup bar = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            bar.spacing = 14f;
            bar.childAlignment = TextAnchor.MiddleCenter;
            bar.childControlWidth = true;
            bar.childControlHeight = true;
            bar.childForceExpandWidth = false;
            bar.childForceExpandHeight = true;

            if (onControls != null)
            {
                Button controls = UIFactory.CreateButton(buttons, UIText.Controls, new Vector2(300f, 60f),
                    delegate { onControls(); });
                UIFactory.SetLayout(controls.gameObject, 300f, 60f);
            }

            Button back = UIFactory.CreateButton(buttons, UIText.Back, new Vector2(300f, 60f),
                delegate { if (onBack != null) onBack(); });
            UIFactory.SetLayout(back.gameObject, 300f, 60f);
        }

        static string NomeInverterY(int jogador)
        {
            PerfilDeJogador.ModoInverterY m = PerfilDeJogador.InverterYModo(jogador);
            if (m == PerfilDeJogador.ModoInverterY.Ligado) return UIText.On;
            if (m == PerfilDeJogador.ModoInverterY.Desligado) return UIText.Off;
            return UIText.ProfileInvertGlobal;
        }

        static string TipsValue()
        {
            if (!GameSettings.TipsEnabled) return UIText.TipsValueOff;
            return GameSettings.TipsPause ? UIText.TipsValueOnPause : UIText.TipsValueOn;
        }

        /// <summary>Desligado → Ligado → Ligado e pausa → Desligado.</summary>
        static void ToggleTips()
        {
            if (!GameSettings.TipsEnabled) { GameSettings.TipsPause = false; GameSettings.TipsEnabled = true; }
            else if (!GameSettings.TipsPause) GameSettings.TipsPause = true;
            else GameSettings.TipsEnabled = false;
        }

        /// <summary>Página "Jogo e acessibilidade": dificuldade, indicadores, efeitos suaves e dicas na tela.</summary>
        void BuildGamePage()
        {
            FirstSelectable = AddCycleRow(pageRoot, UIText.Difficulty,
                delegate { return Dificuldade.Nome; },
                delegate { Dificuldade.Proximo(); });

            AddCycleRow(pageRoot, UIText.ProfileOf,
                delegate { return UIText.ProfilePlayer + (perfilEditado + 1); },
                delegate { perfilEditado = (perfilEditado + 1) % PerfilDeJogador.MaxJogadores; SwitchPage(PageGame); });
            int quem = perfilEditado;
            AddSliderRow(pageRoot, UIText.ProfileSens, PerfilDeJogador.SensMin, PerfilDeJogador.SensMax, "0.00",
                delegate { return PerfilDeJogador.Sensibilidade(quem); }, delegate (float v) { PerfilDeJogador.SetSensibilidade(quem, v); });
            AddCycleRow(pageRoot, UIText.ProfileInvertY,
                delegate { return NomeInverterY(quem); },
                delegate { PerfilDeJogador.ProximoModoInverterY(quem); });
            AddSliderRow(pageRoot, UIText.ProfileFov, PerfilDeJogador.FovMin, PerfilDeJogador.FovMax, "+0;-0;0",
                delegate { return PerfilDeJogador.FovExtra(quem); }, delegate (float v) { PerfilDeJogador.SetFovExtra(quem, Mathf.Round(v)); });

            AddCycleRow(pageRoot, UIText.AutosaveEvery,
                delegate { return AutosaveInteligente.Minutos <= 0 ? UIText.AutosaveOff : AutosaveInteligente.Minutos + UIText.AutosaveMinutes; },
                delegate { AutosaveInteligente.Proximo(); });

            AddCycleRow(pageRoot, UIText.SoundSubtitles,
                delegate { return GameSettings.SoundSubtitles ? UIText.On : UIText.Off; },
                delegate { GameSettings.SoundSubtitles = !GameSettings.SoundSubtitles; });

            AddCycleRow(pageRoot, UIText.Photosensitive,
                delegate { return GameSettings.Photosensitive ? UIText.On : UIText.Off; },
                delegate { GameSettings.Photosensitive = !GameSettings.Photosensitive; });

            AddCycleRow(pageRoot, UIText.NoiseIndicator,
                delegate { return GameSettings.NoiseIndicator ? UIText.On : UIText.Off; },
                delegate { GameSettings.NoiseIndicator = !GameSettings.NoiseIndicator; });

            AddCycleRow(pageRoot, UIText.SoftDamageFx,
                delegate { return GameSettings.SoftDamageFx ? UIText.On : UIText.Off; },
                delegate { GameSettings.SoftDamageFx = !GameSettings.SoftDamageFx; });

            AddCycleRow(pageRoot, UIText.TipsLabel,
                delegate { return TipsValue(); },
                delegate { ToggleTips(); });

            string[] replayText = { UIText.TipsReplayButton };
            AddCycleRow(pageRoot, UIText.TipsReplay,
                delegate { return replayText[0]; },
                delegate { Tutorials.ResetSeen(); replayText[0] = UIText.TipsReplayDone; });

            Button back = UIFactory.CreateButton(pageRoot, UIText.Back, new Vector2(300f, 64f),
                delegate { SwitchPage(PageMain); });
            UIFactory.SetLayout(back.gameObject, 300f, 68f);
        }

        void BuildAudioPage()
        {
            FirstSelectable = AddSliderRow(pageRoot, UIText.MasterVolume, 0f, 1f, "0%",
                delegate { return GameSettings.MasterVolume; }, delegate (float v) { GameSettings.MasterVolume = v; });
            AddSliderRow(pageRoot, UIText.MusicVolume, 0f, 1f, "0%",
                delegate { return GameSettings.MusicVolume; }, delegate (float v) { GameSettings.MusicVolume = v; });
            AddSliderRow(pageRoot, UIText.AmbienceVolume, 0f, 1f, "0%",
                delegate { return GameSettings.AmbienceVolume; }, delegate (float v) { GameSettings.AmbienceVolume = v; });
            AddSliderRow(pageRoot, UIText.EffectsVolume, 0f, 1f, "0%",
                delegate { return GameSettings.EffectsVolume; }, delegate (float v) { GameSettings.EffectsVolume = v; });
            AddSliderRow(pageRoot, UIText.VoiceVolume, 0f, 1f, "0%",
                delegate { return GameSettings.VoiceVolume; }, delegate (float v) { GameSettings.VoiceVolume = v; });
            AddSliderRow(pageRoot, UIText.InterfaceVolume, 0f, 1f, "0%",
                delegate { return GameSettings.InterfaceVolume; }, delegate (float v) { GameSettings.InterfaceVolume = v; });

            Button back = UIFactory.CreateButton(pageRoot, UIText.Back, new Vector2(300f, 64f),
                delegate { SwitchPage(PageMain); });
            UIFactory.SetLayout(back.gameObject, 300f, 68f);
        }

        static RectTransform NewSettingsRow(RectTransform parent, string label)
        {
            RectTransform row = UIFactory.NewRect("Row", parent);
            UIFactory.SetLayout(row.gameObject, -1f, 50f);
            Text text = UIFactory.Label(row, "Label", label, 26, TextAnchor.MiddleLeft, UIFactory.TextColor);
            RectTransform rt = text.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(10f, 0f);
            rt.offsetMax = Vector2.zero;
            return row;
        }

        static Slider AddSliderRow(RectTransform parent, string label, float min, float max, string format,
            Func<float> get, Action<float> set)
        {
            RectTransform row = NewSettingsRow(parent, label);

            Text valueText = UIFactory.Label(row, "Value", get().ToString(format), 24, TextAnchor.MiddleRight, UIFactory.DimTextColor);
            RectTransform vrt = valueText.rectTransform;
            vrt.anchorMin = new Vector2(0.86f, 0f);
            vrt.anchorMax = new Vector2(1f, 1f);
            vrt.offsetMin = Vector2.zero;
            vrt.offsetMax = new Vector2(-6f, 0f);

            Slider slider = UIFactory.CreateSlider(row, new Vector2(300f, 40f), min, max, get(), delegate (float v)
            {
                set(v);
                valueText.text = v.ToString(format);
            });
            RectTransform srt = (RectTransform)slider.transform;
            srt.anchorMin = new Vector2(0.52f, 0f);
            srt.anchorMax = new Vector2(0.85f, 1f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            return slider;
        }

        static Selectable AddCycleRow(RectTransform parent, string label, Func<string> getText, Action onClick)
        {
            RectTransform row = NewSettingsRow(parent, label);
            Text valueLabel;
            Button b = UIFactory.CreateButton(row, getText(), new Vector2(300f, 50f), null, out valueLabel);
            RectTransform brt = (RectTransform)b.transform;
            brt.anchorMin = new Vector2(0.52f, 0.1f);
            brt.anchorMax = new Vector2(1f, 0.9f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = new Vector2(-6f, 0f);
            b.onClick.AddListener(delegate
            {
                onClick();
                valueLabel.text = getText();
            });
            return b;
        }
    }
}
