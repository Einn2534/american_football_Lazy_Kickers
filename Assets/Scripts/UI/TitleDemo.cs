using System;
using LazyKickers.Core;
using LazyKickers.Simulation;
using UnityEngine;

namespace LazyKickers.UI
{
    /// <summary>
    /// Attract demo behind the title: the match field and simulation fed by a throwaway state.
    /// It owns no GameSession or SaveStore and never plays audio, so nothing here can reach the player's save.
    /// </summary>
    public sealed class TitleDemo : MonoBehaviour
    {
        // Counters return to zero once a minute; the players keep running, so the loop has no visible seam.
        internal const int LoopSeconds = 60;
        const int WarmupSeconds = 12, League = 5;
        const float RedrawSeconds = 1f / 30;
        FieldGraphic field;
        FieldEffects effects;
        SimulationClock clock;
        Action step;
        GameSettings applied;
        int loopTicks, ticks;
        float nextRedraw;

        internal FootballSimulation Simulation { get; private set; }
        internal bool Running { get; set; } = true;
        internal bool PortraitTurf { set { if (field.UsePortraitTurf == value) return; field.UsePortraitTurf = value; field.SetVerticesDirty(); } }

        internal static GameState CreateState()
        {
            var state = new GameState
            {
                currentLeague = League, highestLeague = League, tutorialAllSkipped = true,
                paidHires = new[] { 29, 5, 3, 7 }, levels = new[] { 11, 12, 8, 8, 25, 10 },
                roleUnlocked = new[] { true, true, true, true }
            };
            foreach (var hint in state.tutorial) hint.completed = true;
            return state;
        }

        internal void Initialize(UiFactory ui, GameConfig config, GameSettings preferences)
        {
            Simulation = new FootballSimulation(config, CreateState());
            clock = new SimulationClock(config.rules);
            step = Step;
            loopTicks = Mathf.RoundToInt((float)(LoopSeconds / config.rules.tickSeconds));
            ApplyPreferences(preferences);
            // Fill the field before the first frame, while no effects are listening.
            for (int i = Mathf.RoundToInt((float)(WarmupSeconds / config.rules.tickSeconds)); i > 0; i--) Step();

            gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            field = Layer<FieldGraphic>("TitleDemoField", transform);
            field.raycastTarget = false;
            field.Simulation = Simulation;
            effects = Layer<FieldEffects>("TitleDemoEffects", field.transform);
            effects.CountScores = true;
            effects.Initialize(field, ui);
            Simulation.Feedback += effects.Emit;
        }

        internal void ApplyPreferences(GameSettings preferences)
        {
            if (applied == preferences) return;
            applied = preferences;
            // A shaking backdrop would distract from the buttons.
            Simulation.State.settings = new GameSettings
                { reducedEffects = preferences.reducedEffects, numbers = preferences.numbers, shake = false };
        }

        internal void Step()
        {
            Simulation.Step();
            if (++ticks < loopTicks) return;
            ticks = 0;
            ResetCounters(Simulation.State);
        }

        static void ResetCounters(GameState state)
        {
            state.coins = state.lifetimeTD = state.lifetimeIncome = state.seasonTD = state.seasonIncome = 0;
            state.blocks = state.catches = state.passAttempts = 0;
            state.onlineSeconds = state.seasonSeconds = 0;
            Array.Clear(state.roleTD, 0, state.roleTD.Length);
            Array.Clear(state.seasonRoleTD, 0, state.seasonRoleTD.Length);
            var progress = state.leagues[state.currentLeague - 1];
            progress.td = progress.earnedCoins = 0;
            state.offline.ResetSamples();
        }

        void Update()
        {
            if (!Running || Simulation == null) return;
            // A slow frame skips ahead instead of queueing catch-up work behind the buttons.
            clock.Advance(Mathf.Min(Time.unscaledDeltaTime, .1f), step);
            // The match redraws every frame; half that rate is enough for a backdrop.
            if (Time.unscaledTime < nextRedraw) return;
            nextRedraw = Time.unscaledTime + RedrawSeconds - .004f;
            field.Interpolation = Mathf.Clamp01((float)(clock.Remainder / Simulation.Config.rules.tickSeconds));
            field.SetDynamicLayersDirty();
        }

        void OnDestroy()
        {
            if (Simulation != null && effects != null) Simulation.Feedback -= effects.Emit;
        }

        static T Layer<T>(string name, Transform parent) where T : UnityEngine.UI.Graphic
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
            item.transform.SetParent(parent, false);
            UiFactory.Place(item.transform, 0, 0, 1, 1);
            return item.GetComponent<T>();
        }
    }
}
