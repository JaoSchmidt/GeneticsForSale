using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

// clang-format off
namespace GOS
{
    public class Dialog_ShowBuyable : Window
    {
        private readonly Pawn m_negotiator;
        private readonly float m_negotiatorStat;
        private readonly Settlement m_settlement;
        private readonly TransferableSorterDef m_sorter = TransferableSorterDefOf.Category;
        private readonly ITrader m_trader;
        private List<Tradeable> m_cachedTradeables = new List<Tradeable>();
        private Vector2 m_scrollPosition = Vector2.zero;
        private string m_search = "";

        private bool m_showItem = true;

        public Dialog_ShowBuyable(ITrader trader, Pawn negotiator, Settlement settlement)
        {
            forcePause = true;
            absorbInputAroundWindow = true;
            this.m_trader = trader;
            this.m_negotiator = negotiator;
            m_negotiatorStat = this.m_negotiator?.GetStatValue(StatDefOf.TradePriceImprovement) ?? 0f;
            this.m_settlement = settlement;

            TradeSession.playerNegotiator = this.m_negotiator;
            TradeSession.trader = this.m_trader;
            TradeSession.giftMode = false;
            CacheTradeables();
        }

        public override Vector2 InitialSize
        {
            get
            {
                return new Vector2(1024f, Mathf.Min(UI.screenHeight, 1000));
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            float num = 0f;

            // Window title
            Rect titleRect = new Rect(0f, 0f, inRect.width, 60f);
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(titleRect, "GOS.WindowTitle".Translate(m_settlement.Name, (m_settlement.trader.NextRestockTick - Find.TickManager.TicksGame).ToStringTicksToDays()));
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            num += 60f;
            Text.Anchor = TextAnchor.MiddleLeft;

            // Search bar
            Rect labelRect = new Rect(0f, 10f + num, 150f, 30f);
            Widgets.Label(labelRect, "GOS.SearchBar".Translate());
            Rect searchRect = new Rect(labelRect.width + 10f, 10f + num, inRect.width - labelRect.width - 30f, 30f);
            m_search = Widgets.TextField(searchRect, m_search);
            num += 50f;

            // Draw pawn
            if (m_negotiator != null)
            {
                Rect pawnIconRow = new Rect(0f, 10f + num, 40f, 40f);
                Rect pawnTextRow = new Rect(60f, 10f + num, windowRect.width - 60f, 40f);
                Widgets.ThingIcon(pawnIconRow, m_negotiator);
                Widgets.Label(pawnTextRow, "GOS.Pawn".Translate(m_negotiator?.NameFullColored ?? "", m_negotiatorStat.ToStringPercent()));
                num += 50f;
            }

            // Draw goods
            Rect mainRect = new Rect(0f, 10f + num, inRect.width, inRect.height - num - 100f);
            FillMainRect(mainRect, m_search);

            Rect rect4 = new Rect((mainRect.width / 2f) - 80f, mainRect.y + mainRect.height + 40f, 160f, 40f);
            if (Widgets.ButtonText(rect4, "GOS.Quit".Translate(), true, true, true))
            {
                Close(true);
            }
        }

        public void DrawTradeableRow(Rect rect, Tradeable trad, int index)
        {
            if (trad != null && rect != null)
            {
                if (index % 2 == 1) Widgets.DrawLightHighlight(rect);
                Text.Font = GameFont.Small;
                GUI.BeginGroup(rect);
                float num = rect.width;

                Rect tradRect = new Rect(num - 75f, 0f, 75f, rect.height);
                if (trad.CountHeldBy(Transactor.Trader) is int tradCount && tradCount != 0 && trad.IsThing)
                {
                    if (Mouse.IsOver(tradRect))
                    {
                        Widgets.DrawHighlight(tradRect);
                    }
                    Text.Anchor = TextAnchor.MiddleRight;
                    Rect countRect = tradRect;
                    countRect.xMin += 5f;
                    countRect.xMax -= 5f;
                    Widgets.Label(countRect, tradCount.ToStringCached());
                    TooltipHandler.TipRegionByKey(tradRect, "TraderCount");
                    Rect priceRect = new Rect(tradRect.x - 100f, 0f, 100f, rect.height);
                    Text.Anchor = TextAnchor.MiddleRight;
                    DrawPrice(priceRect, trad);
                }
                num -= 590f;
                TransferableUIUtility.DoExtraIcons(trad, rect, ref num);
                if (ModsConfig.IdeologyActive)
                    TransferableUIUtility.DrawCaptiveTradeInfo(trad, TradeSession.trader, rect, ref num);
                Rect idRect = new Rect(0f, 0f, num, rect.height);
                TransferableUIUtility.DrawTransferableInfo(trad, idRect, Color.white);
                GenUI.ResetLabelAlign();
                GUI.EndGroup();
            }
        }

        private void CacheTradeables()
        {
            foreach (Thing t in m_trader.Goods)
            {
              if(t!=null && t.Label.ToLower().StartsWith("gene")){
                Tradeable tradeable = TradeableMatching(t, m_cachedTradeables);
                if (tradeable == null)
                {
                    tradeable = new Tradeable();
                    m_cachedTradeables.Add(tradeable);
                }
                tradeable.AddThing(t, Transactor.Trader);
              }
            }

            m_cachedTradeables =
                (from tr in m_cachedTradeables
                 where !tr.IsCurrency && (m_trader.TraderKind.WillTrade(tr.ThingDef) || !TradeSession.trader.TraderKind.hideThingsNotWillingToTrade)
                 select tr).OrderBy((Tradeable tr) => tr, m_sorter.Comparer).ThenBy((Tradeable tr) => tr.ThingDef.label).ThenBy(delegate (Tradeable tr)
                 {
                     if (tr.AnyThing.TryGetQuality(out QualityCategory result))
                     {
                         return (int)result;
                     }
                     return -1;
                 }).ToList();
        }

        private void DrawPrice(Rect rect, Tradeable trad)
        {
            rect = rect.Rounded();
            if (Mouse.IsOver(rect))
            {
                Widgets.DrawHighlight(rect);
                TooltipHandler.TipRegion(rect, new TipSignal(() => trad.GetPriceTooltip(TradeAction.PlayerBuys), trad.GetHashCode() * 297));
            }
            string label = trad.GetPriceFor(TradeAction.PlayerBuys).ToStringMoney();
            Rect rect2 = new Rect(rect);
            rect2.xMax -= 5f;
            rect2.xMin += 5f;
            if (Text.Anchor == TextAnchor.MiddleLeft)
            {
                rect2.xMax += 300f;
            }
            if (Text.Anchor == TextAnchor.MiddleRight)
            {
                rect2.xMin -= 300f;
            }

            switch (m_trader.TraderKind.PriceTypeFor(trad.ThingDef, TradeAction.PlayerBuys))
            {
                case PriceType.VeryCheap:
                    GUI.color = new Color(0f, 1f, 0f);
                    break;

                case PriceType.Cheap:
                    GUI.color = new Color(0.5f, 1f, 0.5f);
                    break;

                case PriceType.Normal:
                    GUI.color = Color.white;
                    break;

                case PriceType.Expensive:
                    GUI.color = new Color(1f, 0.5f, 0.5f);
                    break;

                case PriceType.Exorbitant:
                    GUI.color = new Color(1f, 0f, 0f);
                    break;
            }

            Widgets.Label(rect2, label);
            GUI.color = Color.white;
        }

        private void FillMainRect(Rect mainRect, string search)
        {
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;

            int line = 9;
            if (m_showItem) line += m_cachedTradeables.FindAll(tr => Is(tr, ThingCategoryDefOf.Items) && tr.ThingDef.label.ToLower().Contains(search.ToLower())).Count;

            float height = line * 30f;
            Rect viewRect = new Rect(0f, 0f, mainRect.width - 16f, height);
            Widgets.BeginScrollView(mainRect, ref m_scrollPosition, viewRect, true);

            float num = 0f;

            Show(ThingCategoryDefOf.Items, viewRect, ref num, ref m_showItem);

            Widgets.EndScrollView();
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private bool Is(Tradeable tr, ThingCategoryDef def) => tr.ThingDef.thingCategories != null && (tr.ThingDef.thingCategories.Contains(def) || tr.ThingDef.thingCategories.FindAll(c => c.Parents.Contains(def)).Any());

        private float Show(ThingCategoryDef cat, Rect viewRect, ref float num, ref bool show)
        {
            int index = 0, n = 0;
            Rect lRect = new Rect(0f, num, viewRect.width, 30f);
            Widgets.CheckboxLabeled(lRect, cat.LabelCap, ref show);
            num += 30f;
            index++;
            if (show)
            {
                foreach (var item in m_cachedTradeables.FindAll(tr => Is(tr, cat) && tr.ThingDef.label.ToLower().Contains(m_search.ToLower())))
                {
                    Rect rect = new Rect(0f, num, viewRect.width, 30f);
                    DrawTradeableRow(rect, item, index);
                    num += 30f;
                    index++;
                    n++;
                }
            }

            if (n > 0)
            {
                Widgets.DrawHighlight(lRect);
            }

            return num;
        }

        private Tradeable TradeableMatching(Thing thing, List<Tradeable> tradeables)
        {
            if (thing == null || tradeables == null)
            {
                return null;
            }
            for (int i = 0; i < tradeables.Count; i++)
            {
                Tradeable tradeable = tradeables[i];
                if (tradeable.HasAnyThing)
                {
                    TransferAsOneMode mode = m_trader.TraderKind.WillTrade(tradeable.ThingDef) ? TransferAsOneMode.Normal : TransferAsOneMode.InactiveTradeable;
                    if (TransferableUtility.TransferAsOne(thing, tradeable.AnyThing, mode))
                    {
                        return tradeable;
                    }
                }
            }
            return null;
        }
    }
}
