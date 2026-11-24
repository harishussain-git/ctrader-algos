using System;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class Rag2RichesMM : Robot
    {
        // ================= PARAMETERS =================

        [Parameter("Base Lot", DefaultValue = 0.01)]
        public double BaseLot { get; set; }

        [Parameter("Win Multiplier", DefaultValue = 1.6)]
        public double WinMultiplier { get; set; }

        [Parameter("Stop Loss (pips)", DefaultValue = 5)]
        public int StopLossPips { get; set; }

        [Parameter("Take Profit (pips)", DefaultValue = 10)]
        public int TakeProfitPips { get; set; }

        [Parameter("Max Win Steps", DefaultValue = 8)]
        public int MaxWinSteps { get; set; }

        // ================= INTERNAL STATE =================

        private double _currentLot;
        private int _winStep;
        private int _tpCount;
        private string _lastResult = "NONE";

        private const string LabelName = "Rag2Riches";

        private TextBlock _infoText;

        // ================= START =================

        protected override void OnStart()
        {
            ResetSequence();
            Positions.Closed += OnPositionClosed;

            _infoText = new TextBlock
            {
                Text = "",
                FontSize = 12
            };

            Chart.AddControl(_infoText);
            UpdateGUI();
        }

        // ================= MAIN LOGIC =================
        // (ENTRY IS INTENTIONALLY SIMPLE / BAD)
        protected override void OnBar()
        {
            if (Positions.Find(LabelName, SymbolName) != null)
                return;

            // simple deterministic entry (placeholder)
            TradeType direction =
                Bars.ClosePrices.Last(1) > Bars.OpenPrices.Last(1)
                ? TradeType.Buy
                : TradeType.Sell;

            ExecuteTrade(direction);
        }

        // ================= TRADE EXECUTION =================

        private void ExecuteTrade(TradeType direction)
        {
            double rawVolume = Symbol.QuantityToVolumeInUnits(_currentLot);
            double normalizedVolume = Symbol.NormalizeVolumeInUnits(rawVolume, RoundingMode.Down);
            long volume = (long)normalizedVolume;

            if (volume < Symbol.VolumeInUnitsMin)
                return;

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

            if (position.NetProfit > 0)
            {
                // ✅ TP → increase lot
                _winStep++;
                _tpCount++;
                _currentLot *= WinMultiplier;
                _lastResult = "TP → LOT UP";

                if (_winStep >= MaxWinSteps)
                {
                    _lastResult = "MAX WIN RESET";
                    ResetSequence();
                }
            }
            else
            {
                // ❌ SL → hard reset
                _lastResult = "SL → RESET";
                ResetSequence();
            }

            UpdateGUI();
        }

        // ================= HELPERS =================

        private void ResetSequence()
        {
            _currentLot = BaseLot;
            _winStep = 0;
        }

        private void UpdateGUI()
        {
            _infoText.Text =
                $"RAG2RICHES MM\n" +
                $"-----------------\n" +
                $"Current Lot : {_currentLot:F3}\n" +
                $"Win Step : {_winStep}\n" +
                $"TP Count : {_tpCount}\n" +
                $"Last Result : {_lastResult}";
        }
    }
}
