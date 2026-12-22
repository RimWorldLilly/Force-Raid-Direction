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

        private int _selectedPriorityDirection = -1;
        private int _priorityDragFrom = -1;
        private int _priorityDragTarget = -1;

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
                        ? (Settings.UsePriorityMode
                            ? "TSA_ForceRaidDirection_PriorityFactionRulesHint".Translate().ToString()
                            : "TSA_ForceRaidDirection_FactionRulesConfigureHint".Translate().ToString())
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
            ls.Label("TSA_ForceRaidDirection_SelectionMethodLabel".Translate().ToString());

            Rect methodRow = ls.GetRect(32f);
            Rect weightedRect = methodRow.LeftPart(0.495f);
            Rect priorityRect = methodRow.RightPart(0.495f);
            Color oldColor = GUI.color;

            GUI.color = Settings.DirectionSelectionMode == ForceRaidDirectionSettings.WeightedSelectionMode
                ? new Color(1f, 0.82f, 0.48f)
                : Color.white;
            if (Widgets.ButtonText(weightedRect, "TSA_ForceRaidDirection_WeightedModeButton".Translate()))
            {
                Settings.DirectionSelectionMode = ForceRaidDirectionSettings.WeightedSelectionMode;
                Settings.Write();
            }

            GUI.color = Settings.UsePriorityMode ? new Color(1f, 0.82f, 0.48f) : Color.white;
            if (Widgets.ButtonText(priorityRect, "TSA_ForceRaidDirection_PriorityModeButton".Translate()))
            {
                Settings.DirectionSelectionMode = ForceRaidDirectionSettings.PrioritySelectionMode;
                Settings.Write();
            }
            GUI.color = oldColor;

            ls.Gap(4f);
            if (Settings.UsePriorityMode)
                DrawPrioritySettings(ls);
            else
                DrawWeightedSettings(ls);

            ls.GapLine();
            DrawSharedSettings(ls);
        }

        private void DrawWeightedSettings(Listing_Standard ls)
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

            if (Widgets.ButtonText(ls.GetRect(28f), "TSA_ForceRaidDirection_DistributeEqually8".Translate()))
            {
                SetAllWeightsEqual(Settings, 50);
                Settings.Write();
                if (Settings.DebugLogging)
                    Log.Message("[TSA.ForceRaidDirection][Defaults] Distributed equally (8-dir) -> 50");
            }
        }

        private void DrawPrioritySettings(Listing_Standard ls)
        {
            if (Settings.DirectionPriorityOrder == null || Settings.DirectionPriorityOrder.Count != 8)
                Settings.NormalizePriorityOrder();

            if (_selectedPriorityDirection < 0 || !Settings.DirectionPriorityOrder.Contains(_selectedPriorityDirection))
                _selectedPriorityDirection = Settings.DirectionPriorityOrder[0];

            ls.Label("TSA_ForceRaidDirection_PriorityOrderHeader".Translate());
            ls.Label("TSA_ForceRaidDirection_PriorityModeSummary".Translate());

            const float rowHeight = 25f;
            Rect panel = ls.GetRect(8f * rowHeight + 10f);
            Widgets.DrawMenuSection(panel);
            Rect listRect = panel.LeftPart(0.78f).ContractedBy(2f);
            Rect actionRect = panel.RightPart(0.20f).ContractedBy(3f);
            int dragControlId = GUIUtility.GetControlID(0x46524450, FocusType.Passive);
            Event currentEvent = Event.current;

            for (int i = 0; i < Settings.DirectionPriorityOrder.Count; i++)
            {
                int directionValue = Settings.DirectionPriorityOrder[i];
                var direction = (EdgeDir)directionValue;
                bool selected = directionValue == _selectedPriorityDirection;
                Rect row = new Rect(listRect.x + 2f, listRect.y + 3f + i * rowHeight, listRect.width - 4f, rowHeight - 2f);
                Rect handleRect = row.RightPartPixels(32f);

                Widgets.DrawBoxSolidWithOutline(
                    row,
                    selected ? new Color(0.13f, 0.25f, 0.39f, 0.95f) : new Color(0.07f, 0.08f, 0.10f, 0.78f),
                    selected ? new Color(0.42f, 0.66f, 0.92f) : new Color(0.28f, 0.31f, 0.35f));
                Widgets.DrawHighlightIfMouseover(row);

                if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0)
                {
                    if (handleRect.Contains(currentEvent.mousePosition))
                    {
                        _selectedPriorityDirection = directionValue;
                        _priorityDragFrom = i;
                        _priorityDragTarget = i;
                        GUIUtility.hotControl = dragControlId;
                        currentEvent.Use();
                    }
                    else if (row.Contains(currentEvent.mousePosition))
                    {
                        _selectedPriorityDirection = directionValue;
                        currentEvent.Use();
                    }
                }

                Rect numberRect = row.LeftPartPixels(42f);
                Rect arrowRect = new Rect(numberRect.xMax, row.y, 48f, row.height);
                Rect labelRect = new Rect(arrowRect.xMax + 4f, row.y, row.width - 42f - 48f - 38f, row.height);
                using (new TextBlock(TextAnchor.MiddleCenter))
                {
                    Widgets.Label(numberRect, (i + 1).ToString() + ".");
                    Widgets.Label(arrowRect, DirectionArrow(direction));
                    Widgets.Label(handleRect, "≡");
                }
                using (new TextBlock(TextAnchor.MiddleLeft))
                    Widgets.Label(labelRect, DirectionLabel(direction));
            }

            HandlePriorityDrag(listRect, dragControlId);

            Rect firstButton = new Rect(actionRect.x + 2f, actionRect.y + 28f, actionRect.width - 4f, 54f);
            Rect lastButton = new Rect(actionRect.x + 2f, firstButton.yMax + 12f, actionRect.width - 4f, 54f);
            if (Widgets.ButtonText(firstButton, "TSA_ForceRaidDirection_PriorityMoveToFirst".Translate()))
                MoveSelectedPriorityDirection(0);
            TooltipHandler.TipRegion(firstButton, "TSA_ForceRaidDirection_PriorityMoveToFirst".Translate());
            if (Widgets.ButtonText(lastButton, "TSA_ForceRaidDirection_PriorityMoveToLast".Translate()))
                MoveSelectedPriorityDirection(Settings.DirectionPriorityOrder.Count - 1);
            TooltipHandler.TipRegion(lastButton, "TSA_ForceRaidDirection_PriorityMoveToLast".Translate());
            TooltipHandler.TipRegion(listRect, "TSA_ForceRaidDirection_PriorityDragHint".Translate());
        }

        private void HandlePriorityDrag(Rect listRect, int dragControlId)
        {
            Event currentEvent = Event.current;
            if (GUIUtility.hotControl != dragControlId)
                return;

            if (currentEvent.type == EventType.MouseDrag)
            {
                if (listRect.Contains(currentEvent.mousePosition))
                {
                    int target = Mathf.FloorToInt((currentEvent.mousePosition.y - listRect.y - 3f) / 25f);
                    _priorityDragTarget = Mathf.Clamp(target, 0, 7);
                }
                currentEvent.Use();
            }
            else if (currentEvent.type == EventType.MouseUp && currentEvent.button == 0)
            {
                if (_priorityDragFrom >= 0 && _priorityDragTarget >= 0)
                    MovePriorityItem(_priorityDragFrom, _priorityDragTarget);

                _priorityDragFrom = -1;
                _priorityDragTarget = -1;
                GUIUtility.hotControl = 0;
                currentEvent.Use();
            }
        }

        private void MoveSelectedPriorityDirection(int targetIndex)
        {
            int fromIndex = Settings.DirectionPriorityOrder.IndexOf(_selectedPriorityDirection);
            if (fromIndex >= 0)
                MovePriorityItem(fromIndex, targetIndex);
        }

        private void MovePriorityItem(int fromIndex, int targetIndex)
        {
            var order = Settings.DirectionPriorityOrder;
            if (fromIndex < 0 || fromIndex >= order.Count)
                return;

            int direction = order[fromIndex];
            order.RemoveAt(fromIndex);
            targetIndex = Mathf.Clamp(targetIndex, 0, order.Count);
            order.Insert(targetIndex, direction);
            _selectedPriorityDirection = direction;
            Settings.Write();
        }

        private static string DirectionArrow(EdgeDir direction)
        {
            switch (direction)
            {
                case EdgeDir.Top: return "↑";
                case EdgeDir.RightTop: return "↗";
                case EdgeDir.Right: return "→";
                case EdgeDir.RightBottom: return "↘";
                case EdgeDir.Bottom: return "↓";
                case EdgeDir.LeftBottom: return "↙";
                case EdgeDir.Left: return "←";
                case EdgeDir.LeftTop: return "↖";
                default: return "?";
            }
        }

        private static string DirectionLabel(EdgeDir direction)
        {
            switch (direction)
            {
                case EdgeDir.Top: return "TSA_ForceRaidDirection_DirectionTop".Translate().ToString();
                case EdgeDir.RightTop: return "TSA_ForceRaidDirection_DirectionRightTop".Translate().ToString();
                case EdgeDir.Right: return "TSA_ForceRaidDirection_DirectionRight".Translate().ToString();
                case EdgeDir.RightBottom: return "TSA_ForceRaidDirection_DirectionRightBottom".Translate().ToString();
                case EdgeDir.Bottom: return "TSA_ForceRaidDirection_DirectionBottom".Translate().ToString();
                case EdgeDir.LeftBottom: return "TSA_ForceRaidDirection_DirectionLeftBottom".Translate().ToString();
                case EdgeDir.Left: return "TSA_ForceRaidDirection_DirectionLeft".Translate().ToString();
                case EdgeDir.LeftTop: return "TSA_ForceRaidDirection_DirectionLeftTop".Translate().ToString();
                default: return direction.ToString();
            }
        }

        private void DrawSharedSettings(Listing_Standard ls)
        {
            var spanRow = ls.GetRect(30f);
            var lab = spanRow.LeftPart(0.58f);
            var slider = spanRow.RightPart(0.42f);
            TooltipHandler.TipRegion(lab, "TSA_ForceRaidDirection_CenterSpanTooltip".Translate());
            string centerPct = $"{(int)Mathf.Round(Settings.SegmentCenterFraction * 100f)}%".Colorize(Color.cyan);
            Widgets.Label(lab, "TSA_ForceRaidDirection_CenterSpanLabel".Translate() + " " + centerPct + " " + "TSA_ForceRaidDirection_CenterSpanSuffix".Translate());
            float cf = Settings.SegmentCenterFraction;
            cf = Widgets.HorizontalSlider(slider, cf, 0.1f, 0.9f, middleAlignment: false, label: "");
            if (Mathf.Abs(cf - Settings.SegmentCenterFraction) > 0.0001f)
                Settings.SegmentCenterFraction = cf;

            var bandRow = ls.GetRect(28f);
            lab = bandRow.LeftPart(0.58f);
            var fld = bandRow.RightPart(0.42f);
            TooltipHandler.TipRegion(lab, "TSA_ForceRaidDirection_BandWidthTooltip".Translate());
            string bandVal = Settings.EdgeBandWidth.ToString().Colorize(Color.cyan);
            Widgets.Label(lab, "TSA_ForceRaidDirection_BandWidthLabel".Translate() + " " + bandVal);
            Widgets.TextFieldNumeric(fld, ref Settings.EdgeBandWidth, ref Settings.EdgeBandWidthBuffer, 2, 24);

            ls.Gap(6f);
            DrawCheckbox(ls, "TSA_ForceRaidDirection_ToggleCenterDrop".Translate().ToString(), ref Settings.CoerceCenterDropToEdgeDrop,
                "TSA_ForceRaidDirection_TooltipCenterDrop".Translate().ToString());
            DrawCheckbox(ls, "TSA_ForceRaidDirection_ToggleMultiSide".Translate().ToString(), ref Settings.CoerceMultiSideToSingleEdge,
                "TSA_ForceRaidDirection_TooltipMultiSide".Translate().ToString());
            DrawCheckbox(ls, "TSA_ForceRaidDirection_ToggleStageAttack".Translate().ToString(),
                ref Settings.ConvertStageThenAttackToImmediate,
                "TSA_ForceRaidDirection_TooltipStageAttack".Translate().ToString());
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

            Settings.DirectionSelectionMode = ForceRaidDirectionSettings.WeightedSelectionMode;
            Settings.DirectionPriorityOrder = ForceRaidDirectionSettings.CreateDefaultPriorityOrder();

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
