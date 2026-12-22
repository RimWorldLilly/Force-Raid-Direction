using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TSA.ForceRaidDirection
{
    public class AdvancedRulesWindow : Window
    {
        private readonly ForceRaidDirectionSettings _settings;
        private Vector2 _scroll;
        private List<Faction> _factions = new();
        private readonly Dictionary<string, int> _selectedPriorityDirections = new();
        private string? _priorityDragFactionKey;
        private int _priorityDragFrom = -1;
        private int _priorityDragTarget = -1;

        public override Vector2 InitialSize => new Vector2(900f, 720f);

        public AdvancedRulesWindow(ForceRaidDirectionSettings settings)
        {
            _settings = settings;

            doCloseX = true;
            absorbInputAroundWindow = true;
            forcePause = false;
            draggable = true;

            closeOnClickedOutside = false;
            onlyOneOfTypeAllowed = true;
            doWindowBackground = true;

            SetupFactionList();
        }

        private void SetupFactionList()
        {
            _settings.RulesByFactionId ??= new Dictionary<string, FactionEdgeRule>();

            _factions = Find.FactionManager.AllFactionsListForReading
                .Where(f => f != null && !f.IsPlayer && !f.def.hidden)
                .OrderBy(f => f.def.LabelCap.Resolve())
                .ThenBy(f => f.Name)
                .ToList();
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 34f), "TSA_ForceRaidDirection_AdvancedRulesTitle".Translate().ToString());
            Text.Font = GameFont.Small;

            Rect body = new Rect(inRect.x, inRect.y + 38f, inRect.width, inRect.height - 78f);
            Rect footer = new Rect(inRect.x, inRect.yMax - 36f, inRect.width, 32f);
            Widgets.DrawMenuSection(body);

            float y = body.y + 4f;
            const float rowH = 26f;
            const float pad = 4f;
            DrawHeader(new Rect(body.x + 6f, y, body.width - 12f, rowH));
            y += rowH + pad;

            float contentH = pad;
            foreach (var faction in _factions)
            {
                var rule = GetOrCreateRule(faction);
                contentH += rowH + pad;
                if (!rule.Enabled) { contentH += pad; continue; }

                contentH += 30f + pad;
                bool priorityResolved =
                    rule.SelectionMode == FactionEdgeRule.PrioritySelectionMode ||
                    (rule.SelectionMode == FactionEdgeRule.InheritGlobalSelectionMode && _settings.UsePriorityMode);

                if (!priorityResolved) contentH += 8f * 28f;
                else if (rule.SelectionMode == FactionEdgeRule.PrioritySelectionMode) contentH += 8f * 23f + 16f;
                else contentH += 30f;
                contentH += pad;
            }

            Rect outRect = new Rect(body.x + 4f, y, body.width - 8f, body.yMax - y - 4f);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, Mathf.Max(outRect.height, contentH));
            Widgets.BeginScrollView(outRect, ref _scroll, viewRect);

            float cy = 0f;
            foreach (var faction in _factions)
            {
                var rule = GetOrCreateRule(faction);
                string label = $"{faction.Name} ({faction.def.LabelCap})";
                Rect row = new Rect(0f, cy, viewRect.width, rowH);
                Widgets.DrawHighlightIfMouseover(row);
                using (new TextBlock(TextAnchor.MiddleLeft))
                    Widgets.Label(row.LeftPart(0.42f), label);

                Rect enableCol = new Rect(row.x + row.width * 0.42f, row.y, 90f, row.height);
                Rect iconRect = new Rect(enableCol.x + (enableCol.width - 24f) * 0.5f, enableCol.y + 1f, 24f, 24f);
                if (Widgets.ButtonImage(iconRect, rule.Enabled ? Widgets.CheckboxOnTex : TexButton.CloseXSmall, doMouseoverSound: true))
                {
                    rule.Enabled = !rule.Enabled;
                    _settings.Write();
                    if (_settings.DebugLogging)
                        Log.Message($"[TSA.ForceRaidDirection][UI] {(rule.Enabled ? "Enabled" : "Disabled")} rule for {faction.GetUniqueLoadID()} {faction.Name}");
                }
                TooltipHandler.TipRegion(iconRect, (rule.Enabled ? "TSA_ForceRaidDirection_StatusEnabled" : "TSA_ForceRaidDirection_StatusDisabled").Translate().ToString());

                Rect fromRect = new Rect(enableCol.xMax + 6f, row.y, 180f, row.height);
                if (Widgets.ButtonText(fromRect, "TSA_ForceRaidDirection_FromVillageButton".Translate().ToString()))
                    TryApplyFromVillage8(faction, rule);
                TooltipHandler.TipRegion(fromRect, "TSA_ForceRaidDirection_FromVillageTooltip".Translate().ToString());

                Rect equalRect = new Rect(fromRect.xMax + 6f, row.y, 180f, row.height);
                if (Widgets.ButtonText(equalRect, "TSA_ForceRaidDirection_DistributeEquallyButton".Translate().ToString()))
                {
                    rule.Left = rule.Right = rule.Top = rule.Bottom =
                    rule.LeftTop = rule.RightTop = rule.LeftBottom = rule.RightBottom = 50;
                    rule.SelectionMode = FactionEdgeRule.WeightedSelectionMode;
                    rule.Enabled = true;
                    _settings.RulesByFactionId[faction.GetUniqueLoadID()] = rule;
                    _settings.Write();
                }
                TooltipHandler.TipRegion(equalRect, "TSA_ForceRaidDirection_DistributeEquallyTooltip".Translate().ToString());

                cy += rowH + pad;
                if (rule.Enabled)
                {
                    cy = DrawFactionSelectionMode(viewRect, cy, faction, rule);
                    bool priorityResolved =
                        rule.SelectionMode == FactionEdgeRule.PrioritySelectionMode ||
                        (rule.SelectionMode == FactionEdgeRule.InheritGlobalSelectionMode && _settings.UsePriorityMode);

                    if (rule.SelectionMode == FactionEdgeRule.PrioritySelectionMode)
                    {
                        rule.EnsurePriorityOrder(_settings.DirectionPriorityOrder);
                        cy = DrawFactionPriorityOrder(viewRect, cy, faction, rule);
                    }
                    else if (priorityResolved)
                    {
                        Widgets.Label(new Rect(0f, cy, viewRect.width, 28f),
                            "TSA_ForceRaidDirection_FactionUsesGlobalPriority".Translate().ToString());
                        cy += 30f;
                    }
                    else
                    {
                        float l = rule.Left, r = rule.Right, t = rule.Top, b = rule.Bottom;
                        float lt = rule.LeftTop, rt = rule.RightTop, lb = rule.LeftBottom, rb = rule.RightBottom;
                        float sum = Mathf.Max(0.0001f, l + r + t + b + lt + rt + lb + rb);

                        cy = DrawEdgeSlider(viewRect, cy, "TSA_ForceRaidDirection_DirectionTop".Translate().ToString(), ref rule.Top, Percent(sum, t), faction.Name);
                        cy = DrawEdgeSlider(viewRect, cy, "TSA_ForceRaidDirection_DirectionBottom".Translate().ToString(), ref rule.Bottom, Percent(sum, b), faction.Name);
                        cy = DrawEdgeSlider(viewRect, cy, "TSA_ForceRaidDirection_DirectionRight".Translate().ToString(), ref rule.Right, Percent(sum, r), faction.Name);
                        cy = DrawEdgeSlider(viewRect, cy, "TSA_ForceRaidDirection_DirectionLeft".Translate().ToString(), ref rule.Left, Percent(sum, l), faction.Name);
                        cy = DrawEdgeSlider(viewRect, cy, "TSA_ForceRaidDirection_DirectionRightTop".Translate().ToString(), ref rule.RightTop, Percent(sum, rt), faction.Name);
                        cy = DrawEdgeSlider(viewRect, cy, "TSA_ForceRaidDirection_DirectionLeftTop".Translate().ToString(), ref rule.LeftTop, Percent(sum, lt), faction.Name);
                        cy = DrawEdgeSlider(viewRect, cy, "TSA_ForceRaidDirection_DirectionRightBottom".Translate().ToString(), ref rule.RightBottom, Percent(sum, rb), faction.Name);
                        cy = DrawEdgeSlider(viewRect, cy, "TSA_ForceRaidDirection_DirectionLeftBottom".Translate().ToString(), ref rule.LeftBottom, Percent(sum, lb), faction.Name);
                        rule.EnsureAnyPositive();
                    }
                }

                _settings.RulesByFactionId[faction.GetUniqueLoadID()] = rule;
                cy += pad;
            }
            Widgets.EndScrollView();

            bool allEnabled = _factions.All(faction => GetOrCreateRule(faction).Enabled);
            string toggleLabel = (allEnabled ? "TSA_ForceRaidDirection_DisableAllButton" : "TSA_ForceRaidDirection_EnableAllButton").Translate().ToString();
            Rect toggleRect = footer.LeftPartPixels(180f);
            if (Widgets.ButtonText(toggleRect, toggleLabel))
            {
                string confirmText = (allEnabled ? "TSA_ForceRaidDirection_ConfirmDisableAll" : "TSA_ForceRaidDirection_ConfirmEnableAll").Translate().ToString();
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(confirmText, () =>
                {
                    foreach (var faction in _factions)
                    {
                        var rule = GetOrCreateRule(faction);
                        rule.Enabled = !allEnabled;
                        _settings.RulesByFactionId[faction.GetUniqueLoadID()] = rule;
                    }
                    _settings.Write();
                }, destructive: allEnabled));
            }

            Rect fromAllRect = new Rect(toggleRect.xMax + 8f, footer.y, 230f, footer.height);
            if (Widgets.ButtonText(fromAllRect, "TSA_ForceRaidDirection_FromVillageAllButton".Translate().ToString()))
            {
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("TSA_ForceRaidDirection_ConfirmFromVillageAll".Translate().ToString(), () =>
                {
                    var map = Find.CurrentMap ?? Find.Maps.FirstOrDefault(m => m.IsPlayerHome);
                    foreach (var faction in _factions)
                    {
                        var rule = GetOrCreateRule(faction);
                        TryApplyFromVillage8(faction, rule, map);
                        _settings.RulesByFactionId[faction.GetUniqueLoadID()] = rule;
                    }
                    _settings.Write();
                }));
            }
            TooltipHandler.TipRegion(fromAllRect, "TSA_ForceRaidDirection_FromVillageAllTooltip".Translate().ToString());

            if (Widgets.ButtonText(footer.RightPartPixels(180f), "TSA_ForceRaidDirection_CloseButton".Translate().ToString()))
                Close();
        }

        private static void DrawHeader(Rect header)
        {
            using (new TextBlock(TextAnchor.MiddleLeft))
                Widgets.Label(header.LeftPart(0.42f), "TSA_ForceRaidDirection_HeaderFaction".Translate().ToString());

            using (new TextBlock(TextAnchor.MiddleCenter))
                Widgets.Label(new Rect(header.x + header.width * 0.42f, header.y, 90f, header.height), "TSA_ForceRaidDirection_HeaderEnabled".Translate().ToString());

            using (new TextBlock(TextAnchor.MiddleCenter))
                Widgets.Label(new Rect(header.x + header.width * 0.42f + 96f, header.y, 180f, header.height), "TSA_ForceRaidDirection_HeaderFromVillage".Translate().ToString());

            using (new TextBlock(TextAnchor.MiddleCenter))
                Widgets.Label(new Rect(header.x + header.width * 0.42f + 96f + 186f, header.y, 180f, header.height), "TSA_ForceRaidDirection_HeaderDistributeEqually".Translate().ToString());
        }

        private float DrawFactionSelectionMode(Rect viewRect, float y, Faction faction, FactionEdgeRule rule)
        {
            Rect row = new Rect(0f, y, viewRect.width, 28f);
            Widgets.Label(row.LeftPart(0.22f), "TSA_ForceRaidDirection_FactionSelectionMethod".Translate().ToString());
            Rect buttons = row.RightPart(0.78f);
            float width = buttons.width / 3f;

            DrawFactionModeButton(new Rect(buttons.x, buttons.y, width - 3f, buttons.height),
                "TSA_ForceRaidDirection_FactionInheritGlobal".Translate().ToString(),
                rule.SelectionMode == FactionEdgeRule.InheritGlobalSelectionMode, faction, rule,
                FactionEdgeRule.InheritGlobalSelectionMode);
            DrawFactionModeButton(new Rect(buttons.x + width, buttons.y, width - 3f, buttons.height),
                "TSA_ForceRaidDirection_FactionWeighted".Translate().ToString(),
                rule.SelectionMode == FactionEdgeRule.WeightedSelectionMode, faction, rule,
                FactionEdgeRule.WeightedSelectionMode);
            DrawFactionModeButton(new Rect(buttons.x + width * 2f, buttons.y, width - 3f, buttons.height),
                "TSA_ForceRaidDirection_FactionPriority".Translate().ToString(),
                rule.SelectionMode == FactionEdgeRule.PrioritySelectionMode, faction, rule,
                FactionEdgeRule.PrioritySelectionMode);
            return y + 32f;
        }

        private void DrawFactionModeButton(Rect rect, string label, bool selected, Faction faction, FactionEdgeRule rule, int mode)
        {
            Color old = GUI.color;
            GUI.color = selected ? new Color(1f, 0.82f, 0.48f) : Color.white;
            if (Widgets.ButtonText(rect, label))
            {
                rule.SelectionMode = mode;
                if (mode == FactionEdgeRule.PrioritySelectionMode)
                    rule.EnsurePriorityOrder(_settings.DirectionPriorityOrder);
                _settings.RulesByFactionId[faction.GetUniqueLoadID()] = rule;
                _settings.Write();
            }
            GUI.color = old;
        }

        private float DrawFactionPriorityOrder(Rect viewRect, float y, Faction faction, FactionEdgeRule rule)
        {
            rule.EnsurePriorityOrder(_settings.DirectionPriorityOrder);
            string key = faction.GetUniqueLoadID();
            if (!_selectedPriorityDirections.TryGetValue(key, out int selected) || !rule.DirectionPriorityOrder.Contains(selected))
                _selectedPriorityDirections[key] = rule.DirectionPriorityOrder[0];

            const float rowHeight = 23f;
            Rect panel = new Rect(0f, y, viewRect.width, 8f * rowHeight + 10f);
            Widgets.DrawMenuSection(panel);
            Rect listRect = panel.LeftPart(0.76f).ContractedBy(2f);
            Rect actionRect = panel.RightPart(0.23f).ContractedBy(3f);
            int dragIdHint = 0x46525000 ^ (key.GetHashCode() & 0x7fff);
            int dragControlId = GUIUtility.GetControlID(dragIdHint, FocusType.Passive);
            Event evt = Event.current;

            for (int i = 0; i < rule.DirectionPriorityOrder.Count; i++)
            {
                int value = rule.DirectionPriorityOrder[i];
                var direction = (EdgeDir)value;
                bool isSelected = value == _selectedPriorityDirections[key];
                Rect item = new Rect(listRect.x + 2f, listRect.y + 3f + i * rowHeight, listRect.width - 4f, rowHeight - 2f);
                Rect handle = item.RightPartPixels(30f);

                Widgets.DrawBoxSolidWithOutline(item,
                    isSelected ? new Color(0.13f, 0.25f, 0.39f, 0.95f) : new Color(0.07f, 0.08f, 0.10f, 0.78f),
                    isSelected ? new Color(0.42f, 0.66f, 0.92f) : new Color(0.28f, 0.31f, 0.35f));
                Widgets.DrawHighlightIfMouseover(item);

                if (evt.type == EventType.MouseDown && evt.button == 0)
                {
                    if (handle.Contains(evt.mousePosition))
                    {
                        _selectedPriorityDirections[key] = value;
                        _priorityDragFactionKey = key;
                        _priorityDragFrom = i;
                        _priorityDragTarget = i;
                        GUIUtility.hotControl = dragControlId;
                        evt.Use();
                    }
                    else if (item.Contains(evt.mousePosition))
                    {
                        _selectedPriorityDirections[key] = value;
                        evt.Use();
                    }
                }

                Rect number = item.LeftPartPixels(40f);
                Rect arrow = new Rect(number.xMax, item.y, 44f, item.height);
                Rect labelRect = new Rect(arrow.xMax + 4f, item.y, item.width - 40f - 44f - 34f, item.height);
                using (new TextBlock(TextAnchor.MiddleCenter))
                {
                    Widgets.Label(number, (i + 1).ToString() + ".");
                    Widgets.Label(arrow, DirectionArrow(direction));
                    Widgets.Label(handle, "≡");
                }
                using (new TextBlock(TextAnchor.MiddleLeft))
                    Widgets.Label(labelRect, DirectionLabel(direction));
            }

            HandleFactionPriorityDrag(listRect, dragControlId, key, rule);
            Rect first = new Rect(actionRect.x + 2f, actionRect.y + 26f, actionRect.width - 4f, 50f);
            Rect last = new Rect(actionRect.x + 2f, first.yMax + 10f, actionRect.width - 4f, 50f);
            if (Widgets.ButtonText(first, "TSA_ForceRaidDirection_PriorityMoveToFirst".Translate().ToString()))
                MoveFactionPriorityDirection(key, rule, 0);
            if (Widgets.ButtonText(last, "TSA_ForceRaidDirection_PriorityMoveToLast".Translate().ToString()))
                MoveFactionPriorityDirection(key, rule, rule.DirectionPriorityOrder.Count - 1);
            TooltipHandler.TipRegion(listRect, "TSA_ForceRaidDirection_PriorityDragHint".Translate().ToString());
            return panel.yMax + 6f;
        }

        private void HandleFactionPriorityDrag(Rect listRect, int dragId, string key, FactionEdgeRule rule)
        {
            Event evt = Event.current;
            if (GUIUtility.hotControl != dragId || _priorityDragFactionKey != key)
                return;

            if (evt.type == EventType.MouseDrag)
            {
                if (listRect.Contains(evt.mousePosition))
                    _priorityDragTarget = Mathf.Clamp(Mathf.FloorToInt((evt.mousePosition.y - listRect.y - 3f) / 23f), 0, 7);
                evt.Use();
            }
            else if (evt.type == EventType.MouseUp && evt.button == 0)
            {
                if (_priorityDragFrom >= 0 && _priorityDragTarget >= 0)
                    MoveFactionPriorityItem(key, rule, _priorityDragFrom, _priorityDragTarget);
                _priorityDragFactionKey = null;
                _priorityDragFrom = -1;
                _priorityDragTarget = -1;
                GUIUtility.hotControl = 0;
                evt.Use();
            }
        }

        private void MoveFactionPriorityDirection(string key, FactionEdgeRule rule, int target)
        {
            if (_selectedPriorityDirections.TryGetValue(key, out int selected))
            {
                int from = rule.DirectionPriorityOrder.IndexOf(selected);
                if (from >= 0)
                    MoveFactionPriorityItem(key, rule, from, target);
            }
        }

        private void MoveFactionPriorityItem(string key, FactionEdgeRule rule, int from, int target)
        {
            rule.EnsurePriorityOrder(_settings.DirectionPriorityOrder);
            var order = rule.DirectionPriorityOrder;
            if (from < 0 || from >= order.Count)
                return;

            int direction = order[from];
            order.RemoveAt(from);
            order.Insert(Mathf.Clamp(target, 0, order.Count), direction);
            _selectedPriorityDirections[key] = direction;
            _settings.RulesByFactionId[key] = rule;
            _settings.Write();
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

        private float DrawEdgeSlider(Rect viewRect, float y, string label, ref int value, string pct, string who)
        {
            const float SliderH = 28f;

            Rect row = new Rect(0, y, viewRect.width, SliderH);
            Rect left = row.LeftPart(0.55f);
            Rect right = row.RightPart(0.45f);

            string cyanVal = $"{value} ({pct})".Colorize(Color.cyan);
            Widgets.Label(left, $"{label}: {cyanVal}");
            float f = value;
            f = Widgets.HorizontalSlider(right, f, 0f, 100f, false, "");
            int i = Mathf.RoundToInt(f);
            if (i != value)
            {
                value = i;
                if (_settings.DebugLogging)
                    Log.Message($"[TSA.ForceRaidDirection][UI] {who} {label} → {value}");
            }

            return y + SliderH;
        }

        private FactionEdgeRule GetOrCreateRule(Faction faction)
        {
            _settings.RulesByFactionId ??= new Dictionary<string, FactionEdgeRule>();
            string key = faction?.GetUniqueLoadID() ?? "";
            if (string.IsNullOrEmpty(key))
                return new FactionEdgeRule(100, 0, 0, 0, 0, 0, 0, 0, false);

            if (!_settings.RulesByFactionId.TryGetValue(key, out var rule) || rule == null)
            {
                rule = new FactionEdgeRule(100, 0, 0, 0, 0, 0, 0, 0, false);
                _settings.RulesByFactionId[key] = rule;
            }
            return rule;
        }

        private void TryApplyFromVillage8(Faction faction, FactionEdgeRule rule, Map? mapOverride = null)
        {
            var map = mapOverride ?? Find.CurrentMap ?? Find.Maps.FirstOrDefault(m => m.IsPlayerHome);
            if (map == null)
            {
                Messages.Message("TSA_ForceRaidDirection_NoCurrentMap".Translate().ToString(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            if (faction != null && SpawnEdgeUtility.TryComputeDirectionalWeightsFromNearestSettlement8(
                    map, faction,
                    out int wl, out int wr, out int wt, out int wb,
                    out int wlt, out int wrt, out int wlb, out int wrb))
            {
                rule.Left = wl; rule.Right = wr; rule.Top = wt; rule.Bottom = wb;
                rule.LeftTop = wlt; rule.RightTop = wrt; rule.LeftBottom = wlb; rule.RightBottom = wrb;
                rule.SelectionMode = FactionEdgeRule.WeightedSelectionMode;
                rule.Enabled = true;
                _settings.RulesByFactionId[faction.GetUniqueLoadID()] = rule;
                _settings.Write();

                if (_settings.DebugLogging)
                    Log.Message($"[TSA.ForceRaidDirection][UI] {faction.GetUniqueLoadID()} {faction.Name}: " +
                                $"T{rule.Top} B{rule.Bottom} R{rule.Right} L{rule.Left} " +
                                $"RT{rule.RightTop} LT{rule.LeftTop} RB{rule.RightBottom} LB{rule.LeftBottom} (enabled)");
            }
            else
            {
                // Fallback
                rule.Left = 100; rule.Right = rule.Top = rule.Bottom = 0;
                rule.LeftTop = rule.RightTop = rule.LeftBottom = rule.RightBottom = 0;
                rule.SelectionMode = FactionEdgeRule.WeightedSelectionMode;
                rule.Enabled = true;
                _settings.RulesByFactionId[faction.GetUniqueLoadID()] = rule;
                _settings.Write();
                if (_settings.DebugLogging)
                    Log.Message($"[TSA.ForceRaidDirection][UI] {faction?.GetUniqueLoadID() ?? "null"} fallback (no settlement)");
            }
        }

        private static string Percent(float sum, float part)
        {
            float p = sum <= 0f ? 0f : (part / sum) * 100f;
            return $"{p:0.#}%";
        }

        private readonly struct TextBlock : System.IDisposable
        {
            private readonly TextAnchor _old;
            public TextBlock(TextAnchor anchor)
            {
                _old = Text.Anchor;
                Text.Anchor = anchor;
            }
            public void Dispose() => Text.Anchor = _old;
        }
    }
}
