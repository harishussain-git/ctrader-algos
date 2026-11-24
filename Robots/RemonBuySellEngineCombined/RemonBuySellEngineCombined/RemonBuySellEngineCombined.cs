using System;
using System.Collections.Generic;
using System.Linq;
using cAlgo.API;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class InstitutionalGridDualEngine_Approach4 : Robot
    {
        // ==================================================
        // PARAMETERS
        // ==================================================
        [Parameter("Grid Size (pips)", DefaultValue = 50)]
        public int GridSizePips { get; set; }

        [Parameter("Volume (units)", DefaultValue = 1000)]
        public int Volume { get; set; }

        [Parameter("Grid Count Each Side", DefaultValue = 50)]
        public int GridCount { get; set; }

        [Parameter("Digital SL (pips)", DefaultValue = 45)]
        public double DigitalSLPips { get; set; }

        [Parameter("Close Buffer (pips)", DefaultValue = 1)]
        public double CloseBufferPips { get; set; }

        // ==================================================
        // GRID ENGINE
        // ==================================================
        private double GridSize;
        private double AnchorPrice;

        // ==================================================
        // STATE ENGINE
        // ==================================================
        private int ActiveGridId;
        private double ActiveGridPrice;
        private double LastPrice;
        private string Direction = "NONE";
        private bool IsInitialized;

        private double NextBuyPrice;
        private double NextSellPrice;

        // ==================================================
        // BUY ENGINE STATE
        // ==================================================
        private HashSet<int> BoughtGridIds = new HashSet<int>();
        private double WorstBuyMoney;
        private double MostProfitableBuyMoney;
        private double TotalProfitableBuyMoney;
        private string WorstBuyGridLabel = "-";
        private List<string> DigitalSLHitBuyGrids = new();
        private List<string> LookingToCloseBuyGrids = new();

        // ==================================================
        // SELL ENGINE STATE
        // ==================================================
        private HashSet<int> SoldGridIds = new HashSet<int>();
        private double WorstSellMoney;
        private double MostProfitableSellMoney;
        private double TotalProfitableSellMoney;
        private string WorstSellGridLabel = "-";
        private List<string> DigitalSLHitSellGrids = new();
        private List<string> LookingToCloseSellGrids = new();

        // ==================================================
        // START
        // ==================================================
        protected override void OnStart()
        {
            GridSize = GridSizePips * Symbol.PipSize;
            InitializeActiveGrid(Symbol.Bid);
            DrawAllGridLines();
            Positions.Closed += OnPositionClosed;

            Print("[START] Institutional Grid Dual Engine (BUY + SELL)");
        }

        // ==================================================
        // MAIN LOOP
        // ==================================================
        protected override void OnTick()
        {
            double price = Symbol.Bid;

            UpdateDirection(price);

            int? hitGridId = DetectHitGrid(price);
            if (hitGridId.HasValue)
            {
                AttemptBuy(hitGridId.Value);
                AttemptSell(hitGridId.Value);
                SetActiveGrid(hitGridId.Value);
            }

            EvaluateDigitalCloseBuy();
            EvaluateDigitalCloseSell();

            UpdateGUI(price);
            LastPrice = price;
        }

        // ==================================================
        // GRID ENGINE
        // ==================================================
        private double GetGridPrice(int gridId)
        {
            return AnchorPrice + gridId * GridSize;
        }

        private void DrawAllGridLines()
        {
            for (int i = -GridCount; i <= GridCount; i++)
                Chart.DrawHorizontalLine($"GRID_{i}", GetGridPrice(i), Color.DarkGray, 1, LineStyle.Dots);
        }

        // ==================================================
        // STATE ENGINE
        // ==================================================
        private void InitializeActiveGrid(double price)
        {
            AnchorPrice = price;
            ActiveGridId = 0;
            ActiveGridPrice = price;
            UpdateNextPrices();
            LastPrice = price;
            IsInitialized = true;
        }

        private void UpdateDirection(double price)
        {
            if (!IsInitialized) return;
            Direction = price > ActiveGridPrice ? "UP" : price < ActiveGridPrice ? "DOWN" : Direction;
        }

        private int? DetectHitGrid(double price)
        {
            if (price >= GetGridPrice(ActiveGridId + 1)) return ActiveGridId + 1;
            if (price <= GetGridPrice(ActiveGridId - 1)) return ActiveGridId - 1;
            return null;
        }

        private void SetActiveGrid(int gridId)
        {
            ActiveGridId = gridId;
            ActiveGridPrice = GetGridPrice(gridId);
            UpdateNextPrices();
        }

        private void UpdateNextPrices()
        {
            NextBuyPrice = ActiveGridPrice + GridSize;
            NextSellPrice = ActiveGridPrice - GridSize;
        }

        // ==================================================
        // BUY OPEN
        // ==================================================
        private void AttemptBuy(int gridId)
        {
            if (Direction != "UP") return;
            if (gridId <= ActiveGridId) return;
            if (BoughtGridIds.Contains(gridId)) return;

            BoughtGridIds.Add(gridId);
            ExecuteMarketOrder(TradeType.Buy, SymbolName, Volume, "GRID_BUY", null, null, $"b{gridId}");
        }

        // ==================================================
        // SELL OPEN
        // ==================================================
        private void AttemptSell(int gridId)
        {
            if (Direction != "DOWN") return;
            if (gridId >= ActiveGridId) return;
            if (SoldGridIds.Contains(gridId)) return;

            SoldGridIds.Add(gridId);
            ExecuteMarketOrder(TradeType.Sell, SymbolName, Volume, "GRID_SELL", null, null, $"s{gridId}");
        }

        // ==================================================
        // DIGITAL CLOSE BUY
        // ==================================================
        private void EvaluateDigitalCloseBuy()
        {
            DigitalSLHitBuyGrids.Clear();
            LookingToCloseBuyGrids.Clear();
            WorstBuyGridLabel = "-";

            var buys = Positions.Where(p => p.Label == "GRID_BUY").ToList();
            if (buys.Count < 2) return;

            var worst = buys.OrderBy(p => p.NetProfit).First();
            if (worst.NetProfit >= 0) return;
            if (Symbol.Bid > worst.EntryPrice - DigitalSLPips * Symbol.PipSize) return;

            WorstBuyMoney = worst.NetProfit;

            var profits = buys.Where(p => p.Id != worst.Id && p.NetProfit > 0)
                              .OrderByDescending(p => p.NetProfit).ToList();

            double need = Math.Abs(worst.NetProfit) + CloseBufferPips;
            double sum = 0;
            List<Position> closeList = new();

            foreach (var p in profits)
            {
                sum += p.NetProfit;
                closeList.Add(p);
                if (sum >= need) break;
            }

            if (sum < need) return;

            WorstBuyGridLabel = worst.Comment;
            ClosePosition(worst);
            foreach (var p in closeList) ClosePosition(p);
        }

        // ==================================================
        // DIGITAL CLOSE SELL
        // ==================================================
        private void EvaluateDigitalCloseSell()
        {
            DigitalSLHitSellGrids.Clear();
            LookingToCloseSellGrids.Clear();
            WorstSellGridLabel = "-";

            var sells = Positions.Where(p => p.Label == "GRID_SELL").ToList();
            if (sells.Count < 2) return;

            var worst = sells.OrderBy(p => p.NetProfit).First();
            if (worst.NetProfit >= 0) return;
            if (Symbol.Ask < worst.EntryPrice + DigitalSLPips * Symbol.PipSize) return;

            WorstSellMoney = worst.NetProfit;

            var profits = sells.Where(p => p.Id != worst.Id && p.NetProfit > 0)
                               .OrderByDescending(p => p.NetProfit).ToList();

            double need = Math.Abs(worst.NetProfit) + CloseBufferPips;
            double sum = 0;
            List<Position> closeList = new();

            foreach (var p in profits)
            {
                sum += p.NetProfit;
                closeList.Add(p);
                if (sum >= need) break;
            }

            if (sum < need) return;

            WorstSellGridLabel = worst.Comment;
            ClosePosition(worst);
            foreach (var p in closeList) ClosePosition(p);
        }

        // ==================================================
        // MEMORY CLEANUP
        // ==================================================
        private void OnPositionClosed(PositionClosedEventArgs e)
        {
            if (e.Position.Label == "GRID_BUY" && e.Position.Comment.StartsWith("b"))
                BoughtGridIds.Remove(int.Parse(e.Position.Comment[1..]));

            if (e.Position.Label == "GRID_SELL" && e.Position.Comment.StartsWith("s"))
                SoldGridIds.Remove(int.Parse(e.Position.Comment[1..]));
        }

        // ==================================================
        // GUI
        // ==================================================
        private void UpdateGUI(double price)
        {
            string gui =
                $"INSTITUTIONAL GRID DUAL ENGINE\n" +
                $"═════════════════════════════\n\n" +

                $"MARKET\n" +
                $"──────\n" +
                $"Price              : {price:F5}\n" +
                $"Direction          : {Direction}\n" +
                $"Grid Size (pips)   : {GridSizePips}\n\n" +

                $"ACTIVE GRID\n" +
                $"───────────\n" +
                $"Active Grid ID     : {ActiveGridId}\n" +
                $"Active Grid Price  : {ActiveGridPrice:F5}\n\n" +

                $"BUY ENGINE\n" +
                $"──────────\n" +
                $"Next Buy Price     : {NextBuyPrice:F5}\n" +
                $"Bought Grids       : {(BoughtGridIds.Any() ? string.Join(", ", BoughtGridIds.Select(g => "b" + g)) : "-")}\n" +
                $"Worst Buy Grid     : {WorstBuyGridLabel}\n" +
                $"Worst Buy Loss     : {WorstBuyMoney:F2}\n" +
                $"Most Profitable    : {MostProfitableBuyMoney:F2}\n" +
                $"Total Profitable   : {TotalProfitableBuyMoney:F2}\n" +
                $"Digital SL Hit     : [{string.Join(", ", DigitalSLHitBuyGrids)}]\n" +
                $"Looking To Close   : [{string.Join(", ", LookingToCloseBuyGrids)}]\n\n" +

                $"SELL ENGINE\n" +
                $"───────────\n" +
                $"Next Sell Price    : {NextSellPrice:F5}\n" +
                $"Sold Grids         : {(SoldGridIds.Any() ? string.Join(", ", SoldGridIds.Select(g => "s" + g)) : "-")}\n" +
                $"Worst Sell Grid    : {WorstSellGridLabel}\n" +
                $"Worst Sell Loss    : {WorstSellMoney:F2}\n" +
                $"Most Profitable    : {MostProfitableSellMoney:F2}\n" +
                $"Total Profitable   : {TotalProfitableSellMoney:F2}\n" +
                $"Digital SL Hit     : [{string.Join(", ", DigitalSLHitSellGrids)}]\n" +
                $"Looking To Close   : [{string.Join(", ", LookingToCloseSellGrids)}]\n";

            Chart.DrawStaticText(
                "GRID_GUI",
                gui,
                VerticalAlignment.Top,
                HorizontalAlignment.Left,
                Color.White
            );

            // --- LINES ---
            Chart.RemoveObject("ACTIVE_GRID");
            Chart.RemoveObject("BUY_LINE");
            Chart.RemoveObject("SELL_LINE");

            Chart.DrawHorizontalLine("ACTIVE_GRID", ActiveGridPrice, Color.White, 2);
            Chart.DrawHorizontalLine("BUY_LINE", NextBuyPrice, Color.Cyan, 2);
            Chart.DrawHorizontalLine("SELL_LINE", NextSellPrice, Color.Orange, 2);
        }

    }
}
