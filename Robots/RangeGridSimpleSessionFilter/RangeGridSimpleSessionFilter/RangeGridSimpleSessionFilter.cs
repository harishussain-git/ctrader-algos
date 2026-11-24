using System;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots
{
    [Robot(AccessRights = AccessRights.None)]
    public class RangeGridFlipNoMM : Robot
    {
        // ===== PARAMETERS =====

        [Parameter("Start Direction", DefaultValue = TradeType.Buy)]
        public TradeType StartDirection { get; set; }

        [Parameter("Grid Pips", DefaultValue = 4)]
        public double GridPips { get; set; }

        [Parameter("Lot Size", DefaultValue = 0.01)]
        public double LotSize { get; set; }

        [Parameter("Max Orders (per engine)", DefaultValue = 6)]
        public int MaxOrders { get; set; }

        [Parameter("Session Start Hour", DefaultValue = 22)]
        public int SessionStartHour { get; set; }

        [Parameter("Session End Hour", DefaultValue = 3)]
        public int SessionEndHour { get; set; }


        // ===== STATE =====

        private TradeType currentDirection;
        private double lastGridPrice;
        private bool engineRunning;

        protected override void OnStart()
        {
            Positions.Closed += OnPositionClosed;
        }

        protected override void OnTick()
        {
            // 🔴 SESSION END CHECK (FIRST LINE)
            if (engineRunning && IsSessionEnded())
            {
                KillAllForSessionEnd();
                return;
            }

            if (!engineRunning)
            {
                if (!IsSessionStartReached())
                    return;

                StartEngine();
                return;
            }

            HandleGrid();
            DrawInfo();
        }



        // ===== ENGINE START =====

        private void StartEngine()
        {
            if (!OpenPosition(StartDirection))
                return;

            currentDirection = StartDirection;
            engineRunning = true;
        }

        // ===== GRID (LOSS ONLY) =====

        private void HandleGrid()
        {
            double grid = GridPips * Symbol.PipSize;

            if (currentDirection == TradeType.Buy)
            {
                if (Symbol.Bid <= lastGridPrice - grid)
                    TryOpenGrid();
            }
            else
            {
                if (Symbol.Ask >= lastGridPrice + grid)
                    TryOpenGrid();
            }
        }

        private void TryOpenGrid()
        {
            if (CountDirection(currentDirection) >= MaxOrders)
            {
                KillEngine(currentDirection);
                return;
            }

            OpenPosition(currentDirection);
        }

        // ===== TP FLIP =====

        private void OnPositionClosed(PositionClosedEventArgs args)
        {
            var p = args.Position;

            if (p.SymbolName != SymbolName)
                return;

            if (!p.Label.StartsWith("RG"))
                return;

            if (args.Reason != PositionCloseReason.TakeProfit)
                return;

            FlipEngine();
        }

        private void FlipEngine()
        {
            currentDirection = currentDirection == TradeType.Buy
                ? TradeType.Sell
                : TradeType.Buy;

            OpenPosition(currentDirection);
        }

        // ===== ORDER EXECUTION =====

        private bool OpenPosition(TradeType direction)
        {
            var result = ExecuteMarketOrder(
                direction,
                SymbolName,
                Symbol.QuantityToVolumeInUnits(LotSize),
                "RG",
                null,
                GridPips
            );

            if (!result.IsSuccessful)
                return false;

            lastGridPrice = result.Position.EntryPrice;
            return true;
        }

        // ===== ENGINE KILL =====

        private void KillEngine(TradeType direction)
        {
            Print($"MAX {direction} ORDERS HIT → ENGINE STOP");

            foreach (var p in Positions)
            {
                if (p.SymbolName == SymbolName &&
                    p.Label.StartsWith("RG") &&
                    p.TradeType == direction)
                {
                    ClosePosition(p);
                }
            }

            engineRunning = false;
        }

        private void KillAllForSessionEnd()
        {
            Print("SESSION END → FORCE CLOSE ALL");

            foreach (var p in Positions)
            {
                if (p.SymbolName == SymbolName && p.Label.StartsWith("RG"))
                    ClosePosition(p);
            }

            engineRunning = false;
        }


        // ===== COUNTERS =====

        private int CountDirection(TradeType direction)
        {
            int c = 0;
            foreach (var p in Positions)
            {
                if (p.SymbolName == SymbolName &&
                    p.Label.StartsWith("RG") &&
                    p.TradeType == direction)
                {
                    c++;
                }
            }
            return c;
        }

        // ===== HELPERS =====

        private bool IsSessionEnded()
        {
            return Server.Time.Hour == SessionEndHour;
        }


        private bool IsSessionStartReached()
        {
            return Server.Time.Hour >= SessionStartHour;
        }

        private void DrawInfo()
        {
            Chart.DrawStaticText(
                "RG_INFO",
                $"Range Grid Flip (No MM)\n" +
                $"Engine: {currentDirection}\n" +
                $"Active Orders: {CountDirection(currentDirection)} / {MaxOrders}",
                VerticalAlignment.Top,
                HorizontalAlignment.Left,
                Color.White
            );
        }

        protected override void OnStop()
        {
            Positions.Closed -= OnPositionClosed;
        }
    }
}
