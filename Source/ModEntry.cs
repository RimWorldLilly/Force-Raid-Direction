using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TSA.ForceRaidDirection
{
    public class Mod_ForceRaidDirection : Mod
    {
        public static ForceRaidDirectionSettings Settings = null!;

        public Mod_ForceRaidDirection(ModContentPack content) : base(content)
        {
            Settings = GetSettings<ForceRaidDirectionSettings>();
            new Harmony("TSA.ForceRaidDirection").PatchAll(typeof(Mod_ForceRaidDirection).Assembly);
        }

        public override string SettingsCategory() => "TSA_ForceRaidDirection_SettingsCategory".Translate().ToString();

        public override void DoSettingsWindowContents(Rect inRect)
        {
            if (Settings == null)
            {
                Widgets.Label(inRect, "TSA_ForceRaidDirection_SettingsNotInitialized".Translate());
                return;
            }

            var ls = new Listing_Standard();
            ls.Begin(inRect);

            DrawGlobalSettings(ls);

            ls.GapLine();

            var row = ls.GetRect(32f);
            bool inGame = Current.Game != null && Find.CurrentMap != null;
            using (new TextBlock(TextAnchor.MiddleLeft))
            {
                Widgets.Label(row.LeftPart(0.65f),
                    inGame
                        ? "TSA_ForceRaidDirection_FactionRulesConfigureHint".Translate().ToString()
                        : "TSA_ForceRaidDirection_FactionRulesAvailableHint".Translate().ToString());
            }

            if (Widgets.ButtonText(row.RightPart(0.35f), "TSA_ForceRaidDirection_OpenAdvancedRules".Translate()))
            {
                if (inGame)
                    Find.WindowStack.Add(new AdvancedRulesWindow(Settings));
                else
                    Messages.Message("TSA_ForceRaidDirection_OpenSaveForFactionRules".Translate(), MessageTypeDefOf.NeutralEvent, false);
            }

            ls.Gap();
            {
                Rect resetRect = ls.GetRect(28f);
                Color prev = GUI.color;
                GUI.color = new Color(1f, 0.5f, 0.5f);
                if (Widgets.ButtonText(resetRect, "TSA_ForceRaidDirection_RestoreDefaults".Translate()))
                {
                    RestoreDefaultsSafe();
                    Event.current?.Use();
                    GUI.color = prev;
                    ls.End();
                    return;
                }
                GUI.color = prev;
            }

            ls.End();
        }

        private void DrawGlobalSettings(Listing_Standard ls)
        {
            ls.Label("TSA_ForceRaidDirection_DefaultWeightsHeader".Translate());

            float l = Settings.WeightLeft, r = Settings.WeightRight, t = Settings.WeightTop, b = Settings.WeightBottom;
            float lt = Settings.WeightLeftTop, rt = Settings.WeightRightTop, lb = Settings.WeightLeftBottom, rb = Settings.WeightRightBottom;
            float sum = Mathf.Max(0.0001f, l + r + t + b + lt + rt + lb + rb);

            DrawEdgeWeightInline(ls, "TSA_ForceRaidDirection_DirectionTop".Translate().ToString(), ref Settings.WeightTop, Percent(sum, t),
                "TSA_ForceRaidDirection_TooltipWeightTop".Translate().ToString());
            DrawEdgeWeightInline(ls, "TSA_ForceRaidDirection_DirectionBottom".Translate().ToString(), ref Settings.WeightBottom, Percent(sum, b),
                "TSA_ForceRaidDirection_TooltipWeightBottom".Translate().ToString());
            DrawEdgeWeightInline(ls, "TSA_ForceRaidDirection_DirectionRight".Translate().ToString(), ref Settings.WeightRight, Percent(sum, r),
                "TSA_ForceRaidDirection_TooltipWeightRight".Translate().ToString());
            DrawEdgeWeightInline(ls, "TSA_ForceRaidDirection_DirectionLeft".Translate().ToString(), ref Settings.WeightLeft, Percent(sum, l),
                "TSA_ForceRaidDirection_TooltipWeightLeft".Translate().ToString());

            DrawEdgeWeightInline(ls, "TSA_ForceRaidDirection_DirectionRightTop".Translate().ToString(), ref Settings.WeightRightTop, Percent(sum, rt),
                "TSA_ForceRaidDirection_TooltipWeightCorner".Translate().ToString());
            DrawEdgeWeightInline(ls, "TSA_ForceRaidDirection_DirectionLeftTop".Translate().ToString(), ref Settings.WeightLeftTop, Percent(sum, lt),
                "TSA_ForceRaidDirection_TooltipWeightCorner".Translate().ToString());
            DrawEdgeWeightInline(ls, "TSA_ForceRaidDirection_DirectionRightBottom".Translate().ToString(), ref Settings.WeightRightBottom, Percent(sum, rb),
                "TSA_ForceRaidDirection_TooltipWeightCorner".Translate().ToString());
            DrawEdgeWeightInline(ls, "TSA_ForceRaidDirection_DirectionLeftBottom".Translate().ToString(), ref Settings.WeightLeftBottom, Percent(sum, lb),
                "TSA_ForceRaidDirection_TooltipWeightCorner".Translate().ToString());

            if (l + r + t + b + lt + rt + lb + rb == 0)
            {
                var warn = ls.GetRect(24f);
                Widgets.DrawBoxSolidWithOutline(warn, new Color(0.25f, 0f, 0f, 0.15f), Color.red);
                Widgets.Label(warn, "TSA_ForceRaidDirection_ZeroWeightsWarning".Translate());
            }

            // NEW: Distribute equally button
            if (Widgets.ButtonText(ls.GetRect(28f), "TSA_ForceRaidDirection_DistributeEqually8".Translate()))
            {
                SetAllWeightsEqual(Settings, 50);
                if (Settings.DebugLogging)
                    Log.Message("[TSA.ForceRaidDirection][Defaults] Distributed equally (8-dir) → 50");
            }

            ls.GapLine();

            {
                var spanRow = ls.GetRect(30f);
                var lab = spanRow.LeftPart(0.58f);
                var slider = spanRow.RightPart(0.42f);
                TooltipHandler.TipRegion(lab,
                    "TSA_ForceRaidDirection_CenterSpanTooltip".Translate());
                string centerPct = $"{(int)Mathf.Round(Settings.SegmentCenterFraction * 100f)}%".Colorize(Color.cyan);
                Widgets.Label(lab, "TSA_ForceRaidDirection_CenterSpanLabel".Translate() + " " + centerPct + " " + "TSA_ForceRaidDirection_CenterSpanSuffix".Translate());
                float cf = Settings.SegmentCenterFraction;
                cf = Widgets.HorizontalSlider(slider, cf, 0.1f, 0.9f, middleAlignment: false, label: "");
                if (Mathf.Abs(cf - Settings.SegmentCenterFraction) > 0.0001f)
                    Settings.SegmentCenterFraction = cf;
            }

            // Band width
            {
                var bandRow = ls.GetRect(28f);
                var lab = bandRow.LeftPart(0.58f);
                var fld = bandRow.RightPart(0.42f);
                TooltipHandler.TipRegion(lab,
                    "TSA_ForceRaidDirection_BandWidthTooltip".Translate());
                string bandVal = Settings.EdgeBandWidth.ToString().Colorize(Color.cyan);
                Widgets.Label(lab, "TSA_ForceRaidDirection_BandWidthLabel".Translate() + " " + bandVal);
                Widgets.TextFieldNumeric(fld, ref Settings.EdgeBandWidth, ref Settings.EdgeBandWidthBuffer, 2, 24);
            }
            ls.Gap(6f);

            DrawCheckbox(ls, "TSA_ForceRaidDirection_ToggleCenterDrop".Translate().ToString(), ref Settings.CoerceCenterDropToEdgeDrop,
                "TSA_ForceRaidDirection_TooltipCenterDrop".Translate().ToString());
            DrawCheckbox(ls, "TSA_ForceRaidDirection_ToggleMultiSide".Translate().ToString(), ref Settings.CoerceMultiSideToSingleEdge,
                "TSA_ForceRaidDirection_TooltipMultiSide".Translate().ToString());

            // NEW: Stage→Immediate toggle
            DrawCheckbox(ls, "TSA_ForceRaidDirection_ToggleStageAttack".Translate().ToString(),
                ref Settings.ConvertStageThenAttackToImmediate,
                "TSA_ForceRaidDirection_TooltipStageAttack".Translate().ToString());

            // NEW: Apply to Manhunter packs
            DrawCheckbox(ls, "TSA_ForceRaidDirection_ToggleManhunter".Translate().ToString(),
                ref Settings.ApplyToManhunters,
                "TSA_ForceRaidDirection_TooltipManhunter".Translate().ToString());

            ls.GapLine();

            DrawCheckbox(ls, "TSA_ForceRaidDirection_ToggleDebugLogging".Translate().ToString(), ref Settings.DebugLogging,
                "TSA_ForceRaidDirection_TooltipDebugLogging".Translate().ToString());
        }

        private void DrawEdgeWeightInline(Listing_Standard ls, string label, ref int value, string normalizedPct, string tooltip)
        {
            ls.Gap(2f);
            var row = ls.GetRect(24f);
            var left = row.LeftPart(0.55f);
            var right = row.RightPart(0.45f);

            TooltipHandler.TipRegion(left, tooltip);
            string cyanVal = $"{value} ({normalizedPct})".Colorize(Color.cyan);
            Widgets.Label(left, $"{label}: {cyanVal}");

            float fVal = value;
            fVal = Widgets.HorizontalSlider(right, fVal, 0f, 100f, false, label: "");
            int iVal = Mathf.RoundToInt(fVal);
            if (iVal != value) value = iVal;
        }

        private static void DrawCheckbox(Listing_Standard ls, string label, ref bool value, string? tooltip = null)
        {
            ls.Gap(2f);
            Rect r = ls.GetRect(24f);
            if (!tooltip.NullOrEmpty()) TooltipHandler.TipRegion(r, tooltip);
            Widgets.CheckboxLabeled(r, label, ref value);
        }

        private static string Percent(float sum, float part)
        {
            float p = sum <= 0f ? 0f : (part / sum) * 100f;
            return $"{p:0.#}%";
        }

        private static void RestoreDefaultsSafe()
        {
            if (Settings == null) return;

            Settings.WeightLeft = 50;
            Settings.WeightRight = 50;
            Settings.WeightTop = 50;
            Settings.WeightBottom = 50;
            Settings.WeightLeftTop = 50;
            Settings.WeightRightTop = 50;
            Settings.WeightLeftBottom = 50;
            Settings.WeightRightBottom = 50;

            Settings.EdgeBandWidth = 8;
            Settings.EdgeBandWidthBuffer = "8";

            Settings.SegmentCenterFraction = 0.5f;

            Settings.CoerceCenterDropToEdgeDrop = true;
            Settings.CoerceMultiSideToSingleEdge = true;

            // NEW default
            Settings.ConvertStageThenAttackToImmediate = false;
            Settings.ApplyToManhunters = true;

            Settings.DebugLogging = true;

            Settings.RulesByFactionId = new Dictionary<string, FactionEdgeRule>();
            Settings.Write();
        }

        // NEW helper
        private static void SetAllWeightsEqual(ForceRaidDirectionSettings s, int value = 50)
        {
            value = Mathf.Clamp(value, 0, 100);
            s.WeightLeft = s.WeightRight = s.WeightTop = s.WeightBottom =
            s.WeightLeftTop = s.WeightRightTop = s.WeightLeftBottom = s.WeightRightBottom = value;
        }

        private readonly struct TextBlock : System.IDisposable
        {
            private readonly TextAnchor _old;
            public TextBlock(TextAnchor anchor) { _old = Text.Anchor; Text.Anchor = anchor; }
            public void Dispose() => Text.Anchor = _old;
        }
    }
}
