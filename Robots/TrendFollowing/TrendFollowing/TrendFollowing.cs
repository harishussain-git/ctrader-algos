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

        [Parameter("Max Orders (per side)", DefaultValue = 4)]
        public int MaxOrders { get; set; }

        [Parameter("Auto Restart Same Day", DefaultValue = true)]
        public bool AutoRestart { get; set; }

        // ===== CORE STATE =====

        private TradeType? currentDirection = null;
        private double lastEntryPrice = 0;
        private double nextGridPrice = 0;

        private DateTime lastSequenceDate = DateTime.MinValue;

        // ===== SEQUENCE TRACKING =====

        private int currentSequenceId = 0;
        private int slHitCount = 0;
        private double slLossAmount = 0.0;

        // ===== START =====

        protected override void OnStart()
        {
            Positions.Closed += OnPositionClosed;
        }

        protected override void OnTick()
        {
            if (currentDirection == null)
            {
                if (!IsSessionStartReached())
                    return;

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
            var pos = args.Position;

            if (pos.SymbolName != SymbolName)
                return;

            if (!pos.Label.StartsWith("TG"))
                return;

            // ===== ONLY REAL STOP LOSS =====
            if (args.Reason != PositionCloseReason.StopLoss)
                return;

            // ===== SEQUENCE FILTER =====
            if (pos.Comment != $"SEQ:{currentSequenceId}")
                return;

            // ===== TRACK SL STATS =====
            slHitCount++;
            slLossAmount += pos.GrossProfit;

            // ===== FLIP ONLY LAST TRADE =====
            if (Math.Abs(pos.EntryPrice - lastEntryPrice) > Symbol.PipSize / 2)
                return;

            HandleStopLossFlip(pos.TradeType);
        }

        // ===== INITIAL ENTRY =====

        private void StartNewSequence()
        {
            currentSequenceId++;
            slHitCount = 0;
            slLossAmount = 0;

            var entryPrice = StartDirection == TradeType.Buy ? Symbol.Ask : Symbol.Bid;

            var result = ExecuteMarketOrder(
                StartDirection,
                SymbolName,
                Symbol.QuantityToVolumeInUnits(LotSize),
                "TG-Init",
                GridPips,
                null,
                $"SEQ:{currentSequenceId}"
            );

            if (!result.IsSuccessful)
                return;

            currentDirection = StartDirection;
            lastEntryPrice = entryPrice;
            nextGridPrice = CalculateNextGridPrice(entryPrice, StartDirection);

            DrawMaxGridLine(lastEntryPrice, currentDirection.Value);
            DrawNextGridLine();

            Print($"SEQ {currentSequenceId} START | Dir={currentDirection} Entry={lastEntryPrice}");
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
            var result = ExecuteMarketOrder(
                direction,
                SymbolName,
                Symbol.QuantityToVolumeInUnits(LotSize),
                "TG-Grid",
                GridPips,
                null,
                $"SEQ:{currentSequenceId}"
            );

            if (!result.IsSuccessful)
                return;

            lastEntryPrice = result.Position.EntryPrice;
            nextGridPrice = CalculateNextGridPrice(lastEntryPrice, direction);

            CheckMaxOrdersPerSide();
            DrawNextGridLine();
        }

        // ===== STOP LOSS FLIP =====

        private void HandleStopLossFlip(TradeType stoppedDirection)
        {
            var newDir = stoppedDirection == TradeType.Buy ? TradeType.Sell : TradeType.Buy;

            var result = ExecuteMarketOrder(
                newDir,
                SymbolName,
                Symbol.QuantityToVolumeInUnits(LotSize),
                "TG-Flip",
                GridPips,
                null,
                $"SEQ:{currentSequenceId}"
            );

            if (!result.IsSuccessful)
                return;

            currentDirection = newDir;
            lastEntryPrice = result.Position.EntryPrice;
            nextGridPrice = CalculateNextGridPrice(lastEntryPrice, newDir);

            CheckMaxOrdersPerSide();
            DrawNextGridLine();
        }

        // ===== PER-SIDE MAX ORDER LOGIC (FIXED) =====

        private void CheckMaxOrdersPerSide()
        {
            int buyCount = 0;
            int sellCount = 0;

            foreach (var pos in Positions)
            {
                if (pos.SymbolName != SymbolName)
                    continue;

                if (pos.Comment != $"SEQ:{currentSequenceId}")
                    continue;

                if (pos.TradeType == TradeType.Buy)
                    buyCount++;

                if (pos.TradeType == TradeType.Sell)
                    sellCount++;
            }

            if (buyCount < MaxOrders && sellCount < MaxOrders)
                return;

            Print($"SEQ {currentSequenceId} END | Buy={buyCount} Sell={sellCount}");

            foreach (var pos in Positions)
            {
                if (pos.SymbolName == SymbolName && pos.Comment == $"SEQ:{currentSequenceId}")
                    ClosePosition(pos);
            }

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
            int active = 0;
            foreach (var p in Positions)
                if (p.Comment == $"SEQ:{currentSequenceId}")
                    active++;

            if (currentDirection == null && active > 0)
                Print("⚠ STATE ERROR: Orders exist but direction NULL");

            if (currentDirection != null && active == 0)
                Print("⚠ STATE ERROR: Direction set but no orders");
        }

        // ===== VISUALS =====

        private const string MaxGridLineName = "TG_MaxGrid";
        private const string NextGridLineName = "TG_NextGrid";

        private void DrawMaxGridLine(double startPrice, TradeType dir)
        {
            double dist = GridPips * Symbol.PipSize * MaxOrders;
            double price = dir == TradeType.Buy ? startPrice + dist : startPrice - dist;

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
            int buy = 0, sell = 0;
            double floating = 0;

            foreach (var p in Positions)
            {
                if (p.Comment != $"SEQ:{currentSequenceId}")
                    continue;

                floating += p.GrossProfit;

                if (p.TradeType == TradeType.Buy) buy++;
                if (p.TradeType == TradeType.Sell) sell++;
            }

            double netPnL = slLossAmount + floating;

            Chart.DrawStaticText(
                "TG_Info",
                $"TrendGrid\n" +
                $"Seq: {currentSequenceId}\n" +
                $"Dir: {currentDirection}\n" +
                $"Buy Count: {buy}\n" +
                $"Sell Count: {sell}\n" +
                $"SL Hits: {slHitCount}\n" +
                $"SL Loss: {slLossAmount:F2}\n" +
                $"Net PnL: {netPnL:F2}",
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
