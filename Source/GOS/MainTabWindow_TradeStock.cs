using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

// clang-format off
namespace GOS
{
    internal class MainTabWindow_TradeStock : MainTabWindow
    {
        private readonly TransferableSorterDef m_sorter = TransferableSorterDefOf.Category;

        private int m_line;
        private float m_count;
        private Pawn m_negotiator;
        private bool m_haveConsole;
        private string m_search = "";
        private string m_lastsearch = ".";
        private float m_negotiatorStat;
        private Vector2 m_scrollPosition;

        private readonly List<Settlement> m_traders = new List<Settlement>();
        private readonly Dictionary<Settlement, string> m_traderRestockIn = new Dictionary<Settlement, string>();
        private readonly Dictionary<ITrader, int> m_traderTileDistance = new Dictionary<ITrader, int>();

        private readonly Dictionary<ITrader, List<Tradeable>> m_cachedTradeableItem = new Dictionary<ITrader, List<Tradeable>>();

        private readonly Dictionary<ITrader, List<Tradeable>> m_cachedTradeableItemS = new Dictionary<ITrader, List<Tradeable>>();

        private readonly Dictionary<Tradeable, string[]> m_priceStrCache = new Dictionary<Tradeable, string[]>();

        private bool m_showItem = true;

        private int m_lineItem;

        public override Vector2 RequestedTabSize => new Vector2(1010f, 640f);

        public override void PreOpen()
        {
            base.PreOpen();
            if (m_negotiator == null || m_negotiator.Dead || m_negotiator.Downed || m_negotiator.Faction != Faction.OfPlayer)
            {
                ResetNegotiator();
                ResetStocks();
            }
            if (m_cachedTradeableItem.Count == 0 || m_traders.Any(t => t.NextRestockTick - Find.TickManager.TicksGame <= 0)) ResetStocks();

            foreach (Settlement t in m_traders.Cast<Settlement>())
            {
                m_traderRestockIn.SetOrAdd(t, (t.NextRestockTick - Find.TickManager.TicksGame).ToStringTicksToDays());
            }

            m_haveConsole = Find.CurrentMap.listerBuildings.allBuildingsColonist.Any(b => b.def.IsCommsConsole && b.GetComp<CompPowerTrader>() is CompPowerTrader ct && ct.PowerOn);
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Small;
            float num = 0f;

            // Search bar
            Rect labelRect = new Rect(0f, 10f + num, 150f, 30f);
            Widgets.Label(labelRect, "GOS.SearchBar".Translate());
            Rect searchRect = new Rect(labelRect.width + 10f, 10f + num, inRect.width - labelRect.width - 116f, 30f);
            m_search = Widgets.TextField(searchRect, m_search);
            // Reset button
            Rect resetRect = new Rect(labelRect.width + searchRect.width + 20f, 10f + num, inRect.width - labelRect.width - searchRect.width - 36f, 30f);
            if (Widgets.ButtonText(resetRect, "GOS.Reset".Translate()))
            {
                ResetStocks();
                ResetNegotiator();
                foreach (Settlement t in m_traders.Cast<Settlement>())
                {
                    m_traderRestockIn.SetOrAdd(t, (t.NextRestockTick - Find.TickManager.TicksGame).ToStringTicksToDays());
                }
            }
            TooltipHandler.TipRegion(resetRect, "GOS.ResetToolTip".Translate());
            num += 50f;

            // Draw pawn
            Text.Anchor = TextAnchor.MiddleLeft;
            if (m_negotiator != null)
            {
                Rect pawnIconRow = new Rect(10f, 10f + num, 40f, 40f);
                Rect pawnTextRow = new Rect(70f, 10f + num, windowRect.width - 70f, 40f);
                Widgets.ThingIcon(pawnIconRow, m_negotiator);
                Widgets.Label(pawnTextRow, "GOS.Pawn".Translate(m_negotiator.NameFullColored, m_negotiatorStat.ToStringPercent()));
                num += 50f;
            }

            Rect mainRect = new Rect(0f, 10f + num, inRect.width, inRect.height - num - 10f);
            if (m_traders.Count > 0 && ((GOS_Mod.settings.needTradeConsole && m_haveConsole) || !GOS_Mod.settings.needTradeConsole))
            {
                // Draw goods
                FillMainRect(mainRect);
            }
            else if (m_traders.Count == 0)
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(mainRect, "GOS.NoTrader".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
            }
            else
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(mainRect, "GOS.NeedTradeConsoleUI".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
            }

            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void ResetStocks()
        {
            m_traders.Clear();
            m_traderTileDistance.Clear();
            m_cachedTradeableItem.Clear();

            m_priceStrCache.Clear();

            m_search = "";
            m_lastsearch = ".";

            m_cachedTradeableItemS.Clear();

            FindValidSettlements();

            if (m_traders.Count > 0)
            {
                foreach (ITrader trader in m_traders)
                {
                    CacheTradeables(trader);
                }
                Sort(m_cachedTradeableItem);
            }
        }

        private void FindValidSettlements()
        {
            var nTile = Find.CurrentMap.Tile;
            var worldGrid = Find.WorldGrid;
            var settlements = Find.World.worldObjects.Settlements;

            for (int i = 0; i < settlements.Count; i++)
            {
                var s = settlements[i];
                int dist = worldGrid.TraversalDistanceBetween(s.Tile, nTile, false);

                var fac = s.Faction;
                if (fac != Faction.OfPlayer &&
                    s.CanTradeNow &&
                    !fac.HostileTo(Faction.OfPlayer) &&
                    (!GOS_Mod.settings.onlyIndustrialAndHigher || (GOS_Mod.settings.onlyIndustrialAndHigher && s.Faction.def.techLevel >= TechLevel.Industrial)))
                {
                    m_traders.Add(s);
                    m_traderTileDistance.Add(s, dist);
                }
            }
        }

        private void CacheTradeables(ITrader trader)
        {
            TradeSession.playerNegotiator = m_negotiator;
            TradeSession.trader = trader;
            TradeSession.giftMode = false;

            foreach (Thing t in trader.Goods)
            {
              if(t.def.IsWithinCategory(ThingCategoryDefOf.Items) && t.Label.ToLower().StartsWith("gene")){
                // Create tradeable
                var tradeable = new Tradeable();
                tradeable.AddThing(t, Transactor.Trader);

                if (!tradeable.IsFavor && tradeable.TraderWillTrade)
                {
                    m_priceStrCache.Add(tradeable, new string[] { tradeable.GetPriceFor(TradeAction.PlayerBuys).ToStringMoney(), tradeable.GetPriceTooltip(TradeAction.PlayerBuys) });
                    AddTo(trader, m_cachedTradeableItem, tradeable);
                }
              }
            }
        }

        private void AddTo(ITrader trader, Dictionary<ITrader, List<Tradeable>> dic, Tradeable toAdd)
        {
            if (dic.ContainsKey(trader)) dic[trader].Add(toAdd);
            else dic.Add(trader, new List<Tradeable> { toAdd });
        }

        private void Sort(Dictionary<ITrader, List<Tradeable>> dic)
        {
            for (int i = 0; i < dic.Keys.Count; i++)
            {
                dic[dic.ElementAt(i).Key] = dic.ElementAt(i).Value.OrderBy((Tradeable tr) => tr, m_sorter.Comparer).ThenBy((Tradeable tr) => tr.ThingDef.label).ThenBy(delegate (Tradeable tr)
                {
                    if (tr.AnyThing.TryGetQuality(out QualityCategory result))
                    {
                        return (int)result;
                    }
                    return -1;
                }).ToList();
            }
        }

        private void ResetNegotiator()
        {
            m_negotiator = null;
            m_negotiatorStat = -1f;

            foreach (Pawn pawn in Find.CurrentMap.mapPawns.FreeColonistsSpawned)
            {
                if (pawn.IsColonist && !pawn.WorkTagIsDisabled(WorkTags.Social))
                {
                    float tempStat = pawn?.GetStatValue(StatDefOf.TradePriceImprovement) ?? 0f;
                    if (tempStat > m_negotiatorStat)
                    {
                        m_negotiatorStat = tempStat;
                        m_negotiator = pawn;
                    }
                }
            }
        }

        private void FillMainRect(Rect mainRect)
        {
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;

            if (m_lastsearch != m_search)
            {
                CacheSearchResult();
                m_lastsearch = m_search;
            }

            Rect viewRect = new Rect(0f, 0f, mainRect.width - 16f, m_line * 30f);
            Widgets.BeginScrollView(mainRect, ref m_scrollPosition, viewRect);

            m_count = 0f;
            if (m_cachedTradeableItem.Count > 0 && m_lineItem > 0) Show("GOS.Items".Translate(), viewRect, mainRect, m_cachedTradeableItemS, ref m_showItem);

            Widgets.EndScrollView();
            Text.Anchor = TextAnchor.UpperLeft;
        }

        public void CacheSearchResult()
        {
            m_line = 0;

            CacheSearchInto(m_cachedTradeableItem, m_cachedTradeableItemS);

            m_lineItem = CountListInDic(m_cachedTradeableItemS);

            if (m_cachedTradeableItem.Count > 0 && m_lineItem > 0 && m_showItem) m_line += m_lineItem + 1;
            else if (m_cachedTradeableItem.Count > 0 && m_lineItem > 0) m_line++;
        }

        private int CountListInDic<T>(Dictionary<ITrader, List<T>> dic)
        {
            int count = 0;
            foreach (var pair in dic)
            {
                count += pair.Value.Count;
            }
            return count;
        }

        private void CacheSearchInto(Dictionary<ITrader, List<Tradeable>> from, Dictionary<ITrader, List<Tradeable>> into)
        {
            foreach (var pair in from)
            {
                into.SetOrAdd(pair.Key, new List<Tradeable>());
                if (m_search != "")
                {
                    foreach (Tradeable tr in pair.Value.ToList().FindAll(tr => tr.Label.ToLower().Contains(m_search.ToLower())))
                    {
                        into[pair.Key].Add(tr);
                    }
                }
                else
                {
                    into[pair.Key].AddRange(from[pair.Key]);
                }
            }
        }

        private void Show<T>(string cat, Rect viewRect, Rect mainRect, Dictionary<ITrader, List<T>> dic, ref bool show)
        {
            bool showS = show;
            int index = 0;
            Rect lRect = new Rect(0f, m_count, viewRect.width, 30f);
            Widgets.CheckboxLabeled(lRect, cat, ref show);
            index++;
            m_count += 30f;

            if (show != showS) CacheSearchResult();
            if (show)
            {
                Widgets.DrawLineHorizontal(lRect.x, lRect.y + 28f, lRect.width);
                Widgets.DrawLineHorizontal(lRect.x, lRect.y, lRect.width);
                foreach (var pair in dic)
                {
                    foreach (var item in pair.Value.Cast<Tradeable>())
                    {
                        if (m_count > m_scrollPosition.y - 5f && m_count < m_scrollPosition.y + mainRect.height)
                        {
                            Rect rect = new Rect(0f, m_count, viewRect.width, 30f);
                            DrawTradeableRow(rect, item, index, pair.Key);
                            index++;
                        }
                        m_count += 30f;
                    }
                }
            }
        }

        public void DrawTradeableRow(Rect rect, Tradeable trad, int index, ITrader trader)
        {
            if (index % 2 == 1) Widgets.DrawLightHighlight(rect);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleRight;
            GUI.BeginGroup(rect);
            float num = rect.width;

            Rect countRect = new Rect(num - 55f, 0f, 55f, rect.height);
            DrawCount(countRect, trad);

            Rect priceRect = new Rect(num - 55f - 55f, 0f, 55f, rect.height);
            DrawPrice(priceRect, trad);

            num -= countRect.width + priceRect.width;

            DrawTraderInfo(rect, trader, ref num);

            DrawThingInfo(rect, trad, num);

            GenUI.ResetLabelAlign();
            GUI.EndGroup();
        }

        private void DrawPrice(Rect rect, Tradeable trad)
        {
            if (Mouse.IsOver(rect))
            {
                Widgets.DrawHighlight(rect);
                TooltipHandler.TipRegion(rect, m_priceStrCache[trad][1]);
            }

            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(rect, m_priceStrCache[trad][0]);
        }

        private void DrawCount(Rect rect, Tradeable trad)
        {
            if (Mouse.IsOver(rect))
            {
                Widgets.DrawHighlight(rect);
                TooltipHandler.TipRegion(rect, "TraderCount".Translate());
            }

            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(rect, trad.CountHeldBy(Transactor.Trader).ToStringCached());
        }

        private void DrawTraderInfo(Rect rect, ITrader trader, ref float num)
        {
            Settlement settlement = trader as Settlement;
            if (settlement.Spawned)
            {
                // Restock info
                Rect settlementRestockRect = new Rect(num - 175f, 0f, 175f, rect.height);
                Widgets.Label(settlementRestockRect, "GOS.BeforeRestock".Translate(m_traderRestockIn[settlement]));
                num -= 175f;
                // Settlement name
                Text.Anchor = TextAnchor.MiddleLeft;
                Rect settlementNameRect = new Rect(num - 120f, 0f, 120f, rect.height);
                Widgets.Label(settlementNameRect, settlement.Name.TrimmedToLength(16));
                num -= 120f;
                // Draw icon
                GUI.color = trader.Faction.Color;
                Rect factionIconRect = new Rect(num - 35f, 0f, 30f, rect.height);
                GUI.DrawTexture(factionIconRect, trader.Faction.def.FactionIcon);
                GUI.color = Color.white;
                num -= 35f;
                // Invisible jump rect
                Rect jumpRect = new Rect(num, 0f, 150f, rect.height);
                if (Mouse.IsOver(jumpRect))
                {
                    Widgets.DrawHighlight(jumpRect);
                    var dist = m_traderTileDistance[settlement] != -1 && m_traderTileDistance[settlement] != int.MaxValue ? "GOS.TilesAway".Translate(settlement.Name, m_traderTileDistance[settlement]) : "GOS.NoPath".Translate();
                    TooltipHandler.TipRegion(jumpRect, dist);
                }
                if (Widgets.ButtonInvisible(jumpRect))
                {
                    CameraJumper.TryJump(settlement.Tile);
                    Find.WorldSelector.ClearSelection();
                    Find.WorldSelector.Select(settlement);
                    Close();
                }
            }
        }

        private void DrawThingInfo(Rect rect, Tradeable trad, float num)
        {
            TransferableUIUtility.DoExtraIcons(trad, rect, ref num);

            Rect idRect = new Rect(0f, 0f, num, rect.height);
            TransferableUIUtility.DrawTransferableInfo(trad, idRect, Color.white);
        }
    }
}
