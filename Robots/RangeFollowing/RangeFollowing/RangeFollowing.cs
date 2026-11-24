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

        [Parameter("Grid Pips", DefaultValue = 10)]
        public double GridPips { get; set; }

        [Parameter("Lot Size", DefaultValue = 0.01)]
        public double LotSize { get; set; }

        [Parameter("Max Orders (per engine)", DefaultValue = 5)]
        public int MaxOrders { get; set; }

        [Parameter("Session Start Hour", DefaultValue = 8)]
        public int SessionStartHour { get; set; }

        // ✅ NEW PARAMETER
        [Parameter("Auto Restart Same Day", DefaultValue = true)]
        public bool AutoRestart { get; set; }

        // ===== STATE =====

        private TradeType currentDirection;
        private double lastGridPrice;
        private bool engineRunning;

        // ✅ DAILY LOCK STATE
        private DateTime lastEngineStopDate = DateTime.MinValue;

        protected override void OnStart()
        {
            Positions.Closed += OnPositionClosed;
        }

        protected override void OnTick()
        {
            if (!engineRunning)
            {
                if (!IsSessionStartReached())
                    return;

                // ✅ DAILY RESTART LOCK
                if (!AutoRestart && lastEngineStopDate.Date == Server.Time.Date)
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

            // ✅ MARK DAY ENGINE STOPPED
            lastEngineStopDate = Server.Time;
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
                $"Active Orders: {CountDirection(currentDirection)} / {MaxOrders}\n" +
                $"AutoRestart: {AutoRestart}\n" +
                $"Last Stop: {lastEngineStopDate:yyyy-MM-dd}",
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
