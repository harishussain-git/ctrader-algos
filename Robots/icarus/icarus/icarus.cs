using cAlgo.API;
using cAlgo.API.Internals;
using System.Linq;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class RangeDualGridStable : Robot
    {
        [Parameter("Base Lot", DefaultValue = 0.01)]
        public double BaseLot { get; set; }

        [Parameter("Grid Pips", DefaultValue = 50)]
        public double GridPips { get; set; }

        [Parameter("Max Orders", DefaultValue = 10)]
        public int MaxOrders { get; set; }

        private double GridStep => GridPips * Symbol.PipSize;
        private double RequiredProfit => BaseLot * GridPips * Symbol.PipValue;

        private int buyTpHits, sellTpHits;
        private int buySuicideHits, sellSuicideHits;

        protected override void OnStart()
        {
            StartBuyEngine();
            StartSellEngine();
        }

        protected override void OnTick()
        {
            HandleBuyEngine();
            HandleSellEngine();
            DrawInfo();
        }

        // ================= BUY ENGINE =================

        private void StartBuyEngine()
        {
            CloseEngine(TradeType.Buy);
            ExecuteMarketOrder(TradeType.Buy, SymbolName,
                Symbol.QuantityToVolumeInUnits(BaseLot), "BUY_ENGINE");
        }

        private void HandleBuyEngine()
        {
            var buys = Positions
                .Where(p => p.SymbolName == SymbolName && p.TradeType == TradeType.Buy)
                .OrderBy(p => p.EntryTime)
                .ToList();

            if (buys.Count == 0) return;

            double lastEntry = buys.Last().EntryPrice;
            double firstEntry = buys.First().EntryPrice;

            double avgPrice = buys.Sum(p => p.EntryPrice * p.VolumeInUnits) /
                              buys.Sum(p => p.VolumeInUnits);

            double tpPrice = avgPrice + GridStep;
            double suicidePrice = firstEntry - (GridStep * MaxOrders);
            double profit = buys.Sum(p => p.NetProfit);

            // STEP GRID (FIXED)
            if (buys.Count < MaxOrders && Symbol.Bid <= lastEntry - GridStep)
            {
                double lot = BaseLot * (buys.Count + 1);
                ExecuteMarketOrder(TradeType.Buy, SymbolName,
                    Symbol.QuantityToVolumeInUnits(lot), "BUY_ENGINE");
            }

            // PROFIT CLOSE
            if (Symbol.Bid >= tpPrice && profit >= RequiredProfit)
            {
                buyTpHits++;
                CloseEngine(TradeType.Buy);
                StartBuyEngine();
            }

            // SUICIDE
            if (Symbol.Bid <= suicidePrice)
            {
                buySuicideHits++;
                CloseEngine(TradeType.Buy);
                StartBuyEngine();
            }

            Chart.DrawHorizontalLine("BUY_TP", tpPrice, Color.Yellow, 2);
            Chart.DrawHorizontalLine("BUY_SUICIDE", suicidePrice, Color.Red, 2);
        }

        // ================= SELL ENGINE =================

        private void StartSellEngine()
        {
            CloseEngine(TradeType.Sell);
            ExecuteMarketOrder(TradeType.Sell, SymbolName,
                Symbol.QuantityToVolumeInUnits(BaseLot), "SELL_ENGINE");
        }

        private void HandleSellEngine()
        {
            var sells = Positions
                .Where(p => p.SymbolName == SymbolName && p.TradeType == TradeType.Sell)
                .OrderBy(p => p.EntryTime)
                .ToList();

            if (sells.Count == 0) return;

            double lastEntry = sells.Last().EntryPrice;
            double firstEntry = sells.First().EntryPrice;

            double avgPrice = sells.Sum(p => p.EntryPrice * p.VolumeInUnits) /
                              sells.Sum(p => p.VolumeInUnits);

            double tpPrice = avgPrice - GridStep;
            double suicidePrice = firstEntry + (GridStep * MaxOrders);
            double profit = sells.Sum(p => p.NetProfit);

            // STEP GRID (FIXED)
            if (sells.Count < MaxOrders && Symbol.Ask >= lastEntry + GridStep)
            {
                double lot = BaseLot * (sells.Count + 1);
                ExecuteMarketOrder(TradeType.Sell, SymbolName,
                    Symbol.QuantityToVolumeInUnits(lot), "SELL_ENGINE");
            }

            // PROFIT CLOSE
            if (Symbol.Ask <= tpPrice && profit >= RequiredProfit)
            {
                sellTpHits++;
                CloseEngine(TradeType.Sell);
                StartSellEngine();
            }

            // SUICIDE
            if (Symbol.Ask >= suicidePrice)
            {
                sellSuicideHits++;
                CloseEngine(TradeType.Sell);
                StartSellEngine();
            }

            Chart.DrawHorizontalLine("SELL_TP", tpPrice, Color.Cyan, 2);
            Chart.DrawHorizontalLine("SELL_SUICIDE", suicidePrice, Color.Red, 2);
        }

        // ================= UTIL =================

        private void CloseEngine(TradeType type)
        {
            foreach (var p in Positions)
                if (p.SymbolName == SymbolName && p.TradeType == type)
                    ClosePosition(p);
        }

        private void DrawInfo()
        {
            Chart.DrawStaticText("INFO",
                $"Range Dual Grid STABLE\n\n" +
                $"Grid: {GridPips} pips\n\n" +
                $"BUY Orders: {Positions.Count(p => p.TradeType == TradeType.Buy)}\n" +
                $"BUY Net P/L: {Positions.Where(p => p.TradeType == TradeType.Buy).Sum(p => p.NetProfit):F2}\n" +
                $"BUY TP Hits: {buyTpHits}\n" +
                $"BUY Suicide Hits: {buySuicideHits}\n\n" +
                $"SELL Orders: {Positions.Count(p => p.TradeType == TradeType.Sell)}\n" +
                $"SELL Net P/L: {Positions.Where(p => p.TradeType == TradeType.Sell).Sum(p => p.NetProfit):F2}\n" +
                $"SELL TP Hits: {sellTpHits}\n" +
                $"SELL Suicide Hits: {sellSuicideHits}",
                VerticalAlignment.Top,
                HorizontalAlignment.Left,
                Color.Lime);
        }
    }
}
