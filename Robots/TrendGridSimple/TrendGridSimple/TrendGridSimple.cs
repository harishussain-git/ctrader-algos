using System;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots
{
    [Robot(AccessRights = AccessRights.None)]
    public class TrendGridSimple : Robot
    {
        // ===== PARAMETERS =====

        [Parameter("Start Direction", DefaultValue = TradeType.Buy)]
        public TradeType StartDirection { get; set; }

        [Parameter("Grid Pips", DefaultValue = 10)]
        public double GridPips { get; set; }

        [Parameter("Lot Size", DefaultValue = 0.01)]
        public double LotSize { get; set; }

        [Parameter("Session Start Hour", DefaultValue = 8)]
        public int SessionStartHour { get; set; }

        [Parameter("Max Orders", DefaultValue = 4)]
        public int MaxOrders { get; set; }

        // ✅ NEW PARAMETER
        [Parameter("Auto Restart Same Day", DefaultValue = true)]
        public bool AutoRestart { get; set; }

        // ===== CORE STATE =====

        private TradeType? currentDirection = null;
        private double lastEntryPrice = 0;
        private double nextGridPrice = 0;

        // ✅ NEW STATE
        private DateTime lastSequenceDate = DateTime.MinValue;

        private int slFlipCount = 0;

        // ===== START =====

        protected override void OnStart()
        {
            Positions.Closed += OnPositionClosed;
        }

        protected override void OnTick()
        {
            // ===== START SEQUENCE ONLY IF IDLE =====
            if (currentDirection == null)
            {
                // Session gate
                if (!IsSessionStartReached())
                    return;

                // Daily lock gate
                if (!AutoRestart && lastSequenceDate.Date == Server.Time.Date)
                    return;

                StartNewSequence();
                return;
            }

            HandleTrendContinuation();
            UpdateInfoPanel();
            ValidateState();
        }

        protected void OnPositionClosed(PositionClosedEventArgs args)
        {
            var position = args.Position;

            if (position.SymbolName != SymbolName)
                return;

            if (!position.Label.StartsWith("TG"))
                return;

            if (args.Reason != PositionCloseReason.StopLoss)
                return;

            // ONLY last trade can flip
            if (Math.Abs(position.EntryPrice - lastEntryPrice) > Symbol.PipSize / 2)
                return;

            HandleStopLossFlip(position.TradeType);
        }

        // ===== INITIAL ENTRY =====

        private void StartNewSequence()
        {
            var entryPrice = StartDirection == TradeType.Buy ? Symbol.Ask : Symbol.Bid;

            var result = ExecuteMarketOrder(
                StartDirection,
                SymbolName,
                Symbol.QuantityToVolumeInUnits(LotSize),
                "TG-Init",
                GridPips,
                null
            );

            if (!result.IsSuccessful)
                return;

            currentDirection = StartDirection;
            lastEntryPrice = entryPrice;
            nextGridPrice = CalculateNextGridPrice(entryPrice, StartDirection);

            DrawMaxGridLine(lastEntryPrice, currentDirection.Value);
            DrawNextGridLine();

            Print($"Sequence started | Dir={currentDirection} Entry={lastEntryPrice} NextGrid={nextGridPrice}");
        }

        // ===== GRID HANDLING =====

        private void HandleTrendContinuation()
        {
            if (currentDirection == TradeType.Buy && Symbol.Ask >= nextGridPrice)
                OpenGridTrade(TradeType.Buy);

            if (currentDirection == TradeType.Sell && Symbol.Bid <= nextGridPrice)
                OpenGridTrade(TradeType.Sell);
        }

        private void OpenGridTrade(TradeType direction)
        {
            if (!ExecuteWithRetry(direction, "TG-Grid", out var entryPrice))
                return;

            lastEntryPrice = entryPrice;
            nextGridPrice = CalculateNextGridPrice(entryPrice, direction);

            CheckMaxOrders();
            DrawNextGridLine();

            Print($"Grid trade | Dir={direction} Entry={entryPrice} NextGrid={nextGridPrice}");
        }

        // ===== STOP LOSS FLIP =====

        private void HandleStopLossFlip(TradeType stoppedDirection)
        {
            var newDirection = stoppedDirection == TradeType.Buy ? TradeType.Sell : TradeType.Buy;

            if (!ExecuteWithRetry(newDirection, "TG-Flip", out var entryPrice))
                return;

            currentDirection = newDirection;
            lastEntryPrice = entryPrice;
            nextGridPrice = CalculateNextGridPrice(entryPrice, newDirection);

            slFlipCount++;
            CheckMaxOrders();
            DrawNextGridLine();

            Print($"SL FLIP | Dir={newDirection} Entry={entryPrice} NextGrid={nextGridPrice}");
        }

        // ===== SAFETY =====

        private void CheckMaxOrders()
        {
            if (GetActiveBotOrders() < MaxOrders)
                return;

            Print("MAX ORDERS HIT → closing all");

            foreach (var pos in Positions)
            {
                if (pos.SymbolName == SymbolName && pos.Label.StartsWith("TG"))
                    ClosePosition(pos);
            }

            // ✅ MARK DAY
            lastSequenceDate = Server.Time;

            ResetState();
        }

        private void ResetState()
        {
            currentDirection = null;
            lastEntryPrice = 0;
            nextGridPrice = 0;
        }

        // ===== HELPERS =====

        private bool ExecuteWithRetry(TradeType direction, string label, out double filledPrice)
        {
            filledPrice = 0;

            for (int i = 1; i <= 3; i++)
            {
                var result = ExecuteMarketOrder(
                    direction,
                    SymbolName,
                    Symbol.QuantityToVolumeInUnits(LotSize),
                    label,
                    GridPips,
                    null
                );

                if (result.IsSuccessful)
                {
                    filledPrice = result.Position.EntryPrice;
                    return true;
                }

                Print($"⚠ Order failed ({label}) attempt {i}");
            }

            return false;
        }

        private int GetActiveBotOrders()
        {
            int count = 0;

            foreach (var pos in Positions)
                if (pos.SymbolName == SymbolName && pos.Label.StartsWith("TG"))
                    count++;

            return count;
        }

        private bool IsSessionStartReached()
        {
            return Server.Time.Hour >= SessionStartHour;
        }

        private double CalculateNextGridPrice(double price, TradeType direction)
        {
            double grid = GridPips * Symbol.PipSize;
            return direction == TradeType.Buy ? price + grid : price - grid;
        }

        private void ValidateState()
        {
            int orders = GetActiveBotOrders();

            if (currentDirection == null && orders > 0)
                Print("⚠ STATE ERROR: Orders exist but direction is NULL");

            if (currentDirection != null && orders == 0)
                Print("⚠ STATE ERROR: Direction set but NO orders");
        }

        // ===== VISUALS =====

        private const string MaxGridLineName = "TG_MaxGrid";
        private const string NextGridLineName = "TG_NextGrid";

        private void DrawMaxGridLine(double startPrice, TradeType direction)
        {
            double distance = GridPips * Symbol.PipSize * MaxOrders;
            double price = direction == TradeType.Buy ? startPrice + distance : startPrice - distance;

            Chart.RemoveObject(MaxGridLineName);
            Chart.DrawHorizontalLine(MaxGridLineName, price, Color.Red, 2, LineStyle.Dots);
        }

        private void DrawNextGridLine()
        {
            Chart.RemoveObject(NextGridLineName);
            Chart.DrawHorizontalLine(NextGridLineName, nextGridPrice, Color.Yellow, 1);
        }

        private void UpdateInfoPanel()
        {
            Chart.DrawStaticText(
                "TG_Info",
                $"TrendGrid\nDirection: {currentDirection}\nActive Orders: {GetActiveBotOrders()}\nSL Flips: {slFlipCount}",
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
