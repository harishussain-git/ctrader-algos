using System;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class SafeMartingaleLondon : Robot
    {
        // ================= PARAMETERS =================

        [Parameter("Base Lot", DefaultValue = 0.01)]
        public double BaseLot { get; set; }

        [Parameter("Multiplier", DefaultValue = 1.5)]
        public double Multiplier { get; set; }

        [Parameter("Stop Loss (pips)", DefaultValue = 5)]
        public int StopLossPips { get; set; }

        [Parameter("Take Profit (pips)", DefaultValue = 10)]
        public int TakeProfitPips { get; set; }

        [Parameter("Max Steps", DefaultValue = 30)]
        public int MaxSteps { get; set; }

        [Parameter("Max Lot Cap", DefaultValue = 5.0)]
        public double MaxLotCap { get; set; }

        [Parameter("London Start Hour (UTC)", DefaultValue = 8)]
        public int LondonStart { get; set; }

        [Parameter("London End Hour (UTC)", DefaultValue = 17)]
        public int LondonEnd { get; set; }

        // ================= INTERNAL STATE =================

        private double _currentLot;
        private int _currentStep;

        private const string LabelName = "SafeMartingale";

        // ================= START =================

        protected override void OnStart()
        {
            ResetSequence();
            Positions.Closed += OnPositionClosed;
        }

        // ================= MAIN LOGIC =================

        protected override void OnBar()
        {
            // Session filter
            if (!IsLondonSession())
                return;

            // Only one position at a time
            if (Positions.Find(LabelName, SymbolName) != null)
                return;

            // Safety step cap
            if (_currentStep >= MaxSteps)
            {
                Print("Max martingale steps reached. EA stopped.");
                Stop();
                return;
            }

            // Simple deterministic entry (previous candle direction)
            TradeType direction =
                Bars.ClosePrices.Last(1) > Bars.OpenPrices.Last(1)
                ? TradeType.Buy
                : TradeType.Sell;

            ExecuteTrade(direction);
        }

        // ================= TRADE EXECUTION =================

        private void ExecuteTrade(TradeType direction)
        {
            double lot = Math.Min(_currentLot, MaxLotCap);

            // LOT → VOLUME (version-safe)
            double rawVolume = Symbol.QuantityToVolumeInUnits(lot);

            double normalizedVolume = Symbol.NormalizeVolumeInUnits(
                rawVolume,
                RoundingMode.Down
            );

            long volume = (long)normalizedVolume;

            if (volume < Symbol.VolumeInUnitsMin)
            {
                Print($"Volume too small after normalization: {volume}");
                return;
            }

            ExecuteMarketOrder(
                direction,
                SymbolName,
                volume,
                LabelName,
                StopLossPips,
                TakeProfitPips
            );
        }

        // ================= POSITION CLOSED =================

        private void OnPositionClosed(PositionClosedEventArgs args)
        {
            var position = args.Position;

            if (position.Label != LabelName)
                return;

            if (position.NetProfit < 0)
            {
                // Loss → increase lot
                _currentStep++;
                _currentLot *= Multiplier;
                _currentLot = Math.Min(_currentLot, MaxLotCap);
            }
            else
            {
                // Win → reset
                ResetSequence();
            }
        }

        // ================= HELPERS =================

        private bool IsLondonSession()
        {
            int hour = Server.Time.Hour;
            return hour >= LondonStart && hour < LondonEnd;
        }

        private void ResetSequence()
        {
            _currentLot = BaseLot;
            _currentStep = 0;
        }
    }
}
