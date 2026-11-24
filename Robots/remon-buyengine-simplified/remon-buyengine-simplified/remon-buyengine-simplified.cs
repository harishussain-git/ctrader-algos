using System;
using System.Collections.Generic;
using System.Linq;
using cAlgo.API;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class InstitutionalGridBuyEngine_Approach4 : Robot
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
        private double AnchorPrice;   // <<< NEW (exact, real price)

        // ==================================================
        // STATE ENGINE
        // ==================================================
        private int ActiveGridId;     // <<< RELATIVE GRID INDEX (0, +1, -1)
        private double ActiveGridPrice;
        private double LastPrice;
        private string Direction = "NONE";
        private bool IsInitialized = false;
        private double WorstBuyPips = 0;
        private double ProfitPoolPips = 0;
        private double WorstBuyMoney = 0;
        private double MostProfitableBuyMoney = 0;
        private double TotalProfitableMoney = 0;
        private List<string> DigitalSLHitBuyGrids = new List<string>();
        private List<string> LookingToCloseBuyGrids = new List<string>();
        private string WorstBuyGridLabel = "-";
        private double NextBuyPrice;

        // ==================================================
        // TRADE ENGINE
        // ==================================================
        private HashSet<int> BoughtGridIds = new HashSet<int>();

        // ==================================================
        // START
        // ==================================================
        protected override void OnStart()
        {
            GridSize = GridSizePips * Symbol.PipSize;

            InitializeActiveGrid(Symbol.Bid);
            DrawAllGridLines();
            Positions.Closed += OnPositionClosed;
            Print("[START] Institutional Grid Buy Engine (Approach 4 | Anchor Model)");


        }

        // ==================================================
        // TRADE ENGINE (ADVANCED DIGITAL CLOSE)
        // ==================================================
        private void EvaluateDigitalClose()
        {
            DigitalSLHitBuyGrids.Clear();
            LookingToCloseBuyGrids.Clear();
            WorstBuyGridLabel = "-";

            WorstBuyMoney = 0;
            MostProfitableBuyMoney = 0;
            TotalProfitableMoney = 0;

            var buys = Positions
                .Where(p => p.SymbolName == SymbolName &&
                            p.TradeType == TradeType.Buy &&
                            p.Label == "GRID_BUY")
                .ToList();

            if (buys.Count < 2)
                return;

            // 1️⃣ Find WORST losing buy (by money)
            var worstBuy = buys
                .OrderBy(p => p.NetProfit)
                .FirstOrDefault();

            if (worstBuy == null || worstBuy.NetProfit >= 0)
                return;

            WorstBuyMoney = worstBuy.NetProfit;

            // 2️⃣ Check REAL Digital SL hit (price-based)
            if (!IsDigitalSLHit(worstBuy))
                return;

            foreach (var buy in buys)
            {
                if (IsDigitalSLHit(buy))
                {
                    DigitalSLHitBuyGrids.Add(buy.Comment);
                }
            }


            double lossToCover = Math.Abs(worstBuy.NetProfit) + CloseBufferPips;

            // 3️⃣ Collect profitable buys (highest first)
            var profitableBuys = buys
                .Where(p => p.Id != worstBuy.Id && p.NetProfit > 0)
                .OrderByDescending(p => p.NetProfit)
                .ToList();

            if (!profitableBuys.Any())
                return;

            MostProfitableBuyMoney = profitableBuys.First().NetProfit;
            TotalProfitableMoney = profitableBuys.Sum(p => p.NetProfit);

            // 4️⃣ Accumulate MINIMUM required profits
            double accumulated = 0;
            List<Position> toClose = new List<Position>();

            foreach (var p in profitableBuys)
            {
                accumulated += p.NetProfit;
                toClose.Add(p);

                if (accumulated >= lossToCover)
                    break;
            }

            if (accumulated < lossToCover)
                return;


            LookingToCloseBuyGrids.AddRange(
profitableBuys
    .Take(toClose.Count)
    .Select(p => p.Comment)
);



            LookingToCloseBuyGrids.Add(worstBuy.Comment);


            // 5️⃣ EXECUTE CLOSE (ONE LOSS + MIN PROFITS)
            Print($"[DIGITAL CLOSE] Loss={WorstBuyMoney:F2} | Cover={accumulated:F2}");

            ClosePosition(worstBuy);
            WorstBuyGridLabel = worstBuy.Comment; // e.g. "b0"

            foreach (var p in toClose)
                ClosePosition(p);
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
                SetActiveGrid(hitGridId.Value);
            }

            EvaluateDigitalClose();

            UpdateGUI(price);
            LastPrice = price;
        }

        // ==================================================
        // GRID ENGINE (ANCHOR-BASED)
        // ==================================================
        private double GetGridPrice(int gridId)
        {
            return AnchorPrice + gridId * GridSize;
        }

        private void DrawAllGridLines()
        {
            for (int i = -GridCount; i <= GridCount; i++)
            {
                double price = AnchorPrice + i * GridSize;

                Chart.DrawHorizontalLine(
                    $"GRID_{i}",
                    price,
                    Color.DarkGray,
                    1,
                    LineStyle.Dots
                );
            }
        }

        // ==================================================
        // STATE ENGINE
        // ==================================================
        private void InitializeActiveGrid(double price)
        {
            AnchorPrice = price;        // <<< EXACT CURRENT PRICE
            ActiveGridId = 0;           // <<< RELATIVE ZERO GRID
            ActiveGridPrice = AnchorPrice;
            UpdateNextBuyPrice();
            LastPrice = price;
            IsInitialized = true;
        }

        private void UpdateDirection(double price)
        {
            if (!IsInitialized)
                return;

            if (price > ActiveGridPrice)
                Direction = "UP";
            else if (price < ActiveGridPrice)
                Direction = "DOWN";
        }


        private int? DetectHitGrid(double price)
        {
            double upperGrid = GetGridPrice(ActiveGridId + 1);
            double lowerGrid = GetGridPrice(ActiveGridId - 1);

            if (price >= upperGrid)
                return ActiveGridId + 1;

            if (price <= lowerGrid)
                return ActiveGridId - 1;

            return null;
        }

        private void SetActiveGrid(int gridId)
        {
            ActiveGridId = gridId;
            ActiveGridPrice = GetGridPrice(gridId);
            UpdateNextBuyPrice();
        }

        private void UpdateNextBuyPrice()
        {
            NextBuyPrice = ActiveGridPrice + GridSize;
        }


        // ==================================================
        // TRADE ENGINE (OPEN ONLY)
        // ==================================================
        private void AttemptBuy(int gridId)
        {
            // Buy only on UP direction and upper grid
            if (Direction != "UP")
                return;

            if (gridId <= ActiveGridId)
                return;

            if (BoughtGridIds.Contains(gridId))
                return;

            BoughtGridIds.Add(gridId);

            ExecuteMarketOrder(
                TradeType.Buy,
                SymbolName,
                Volume,
                "GRID_BUY",
                null,
                null,
                $"b{gridId}"
            );

            Print($"[BUY] Grid=b{gridId} Price={GetGridPrice(gridId):F5}");
        }

        private bool IsDigitalSLHit(Position buy)
        {
            double digitalSLPrice = buy.EntryPrice - DigitalSLPips * Symbol.PipSize;
            return Symbol.Bid <= digitalSLPrice;
        }


        // ==================================================
        // GRID MEMORY CLEANUP (EVENT-BASED, CORRECT WAY)
        // ==================================================
        private void OnPositionClosed(PositionClosedEventArgs args)
        {
            var position = args.Position;

            if (position.SymbolName != SymbolName)
                return;

            if (position.Label != "GRID_BUY")
                return;

            // Expecting comment like "b3"
            if (!string.IsNullOrEmpty(position.Comment) && position.Comment.StartsWith("b"))
            {
                if (int.TryParse(position.Comment.Substring(1), out int gridId))
                {
                    if (BoughtGridIds.Remove(gridId))
                    {
                        Print($"[GRID RELEASED] b{gridId} removed from BoughtGridIds");
                    }
                }
            }
        }



        // ==================================================
        // GUI ENGINE
        // ==================================================
        private void UpdateGUI(double price)
        {
            double upperGrid = NextBuyPrice;
            double lowerGrid = GetGridPrice(ActiveGridId - 1);

            string gui =
                $"INSTITUTIONAL GRID BUY ENGINE\n" +
                $"─────────────────────────────\n\n" +
                $"Current Price     : {price:F5}\n" +
                $"Direction         : {Direction}\n\n" +
                $"Active Grid ID    : b{ActiveGridId}\n" +
                $"Active Grid Price : {ActiveGridPrice:F5}\n\n" +
                $"Upper Grid        : {upperGrid:F5}\n" +
                $"Lower Grid        : {lowerGrid:F5}\n\n" +
                $"Bought Grids:\n" +
                $"{(BoughtGridIds.Any() ? string.Join(", ", BoughtGridIds.Select(g => "b" + g)) : "-")}\n\n" +

                // ✅ THIS PART FIXES THE WARNINGS
                $"CLOSING STATUS\n" +
                $"─────────────────────────────\n" +
                $"Worst Buy Grid      : {WorstBuyGridLabel}\n" +
                $"Worst Buy Loss    : {WorstBuyMoney:F2}\n" +
                $"Most Profitable   : {MostProfitableBuyMoney:F2}\n" +
                $"Total Profitable  : {TotalProfitableMoney:F2}" +
                $"Digital SL Hit Buys : [{string.Join(", ", DigitalSLHitBuyGrids)}]\n" +
                $"Looking To Close    : [{string.Join(", ", LookingToCloseBuyGrids)}]\n";


            Chart.DrawStaticText(
                "GRID_GUI",
                gui,
                VerticalAlignment.Top,
                HorizontalAlignment.Left,
                Color.White
            );

            Chart.RemoveObject("ACTIVE_GRID");
            Chart.RemoveObject("UPPER_GRID");
            Chart.RemoveObject("LOWER_GRID");

            Chart.DrawHorizontalLine("ACTIVE_GRID", ActiveGridPrice, Color.White, 2);
            Chart.DrawHorizontalLine("UPPER_GRID", upperGrid, Color.Cyan, 2);
            Chart.DrawHorizontalLine("LOWER_GRID", lowerGrid, Color.Yellow, 2);
        }
    }
}
