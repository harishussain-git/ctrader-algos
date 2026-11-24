using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC)]
    public class ManualSignalRag2Rich : Robot
    {
        // ================= PARAMETERS =================
        [Parameter("CSV File Name", DefaultValue = "Signals.csv")]
        public string CsvFileName { get; set; }

        [Parameter("Base Lot Size", DefaultValue = 1)]
        public int BaseLotSize { get; set; }

        [Parameter("Multiply By", DefaultValue = 3)]
        public int MultiplyBy { get; set; }

        [Parameter("TP Multiplier", DefaultValue = 3)]
        public int TpMultiplier { get; set; }

        [Parameter("Use Breakeven", DefaultValue = true)]
        public bool UseBreakeven { get; set; }

        // ================= INTERNAL STATE =================
        private int currentLot;
        private int tradedCount, winCount, lossCount;
        private string lastResult = "None";
        private bool breakevenActivated = false;

        private DateTime lastCsvReload = DateTime.MinValue;

        private Dictionary<string, Signal> signals = new Dictionary<string, Signal>();

        private const string GUI_ID = "RAG_GUI";

        private int lastTradeSLPips = 0;

        // ================= SIGNAL MODEL =================
        private class Signal
        {
            public string Id;
            public DateTime ActivateTime;
            public double Price;
            public TradeType Type;
            public int StopLossPips;
            public bool IsActive;
            public bool IsTriggered;
        }

        // ================= START =================
        protected override void OnStart()
        {
            currentLot = BaseLotSize;
            LoadCsv();

            Positions.Closed += OnPositionClosed;

            Print("✅ Manual Signal Rag2Rich started");
            UpdateGUI();
        }

        // ================= CSV LOAD =================
        private void LoadCsv()
        {
            string path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "cTrader", "Files", CsvFileName);

            if (!File.Exists(path))
            {
                Print("❌ CSV not found: {0}", path);
                return;
            }

            DateTime writeTime = File.GetLastWriteTime(path);
            if (writeTime == lastCsvReload)
                return;

            signals.Clear();

            foreach (var line in File.ReadAllLines(path).Skip(1))
            {
                var p = line.Split(',');

                DateTime date = DateTime.Parse(p[0]);
                TimeSpan time = TimeSpan.Parse(p[1]);
                DateTime activate = date.Date + time;

                double price = double.Parse(p[2]);
                TradeType type = p[3].Trim().ToUpper() == "B" ? TradeType.Buy : TradeType.Sell;
                int sl = int.Parse(p[4]);

                string id = $"{activate:yyyyMMddHHmm}_{price}_{type}";

                signals[id] = new Signal
                {
                    Id = id,
                    ActivateTime = activate,
                    Price = price,
                    Type = type,
                    StopLossPips = sl,
                    IsActive = false,
                    IsTriggered = false
                };

                Print("📄 CSV Signal | ID={0} | Activate={1} | Price={2} | Type={3} | SL={4}",
                    id, activate, price, type, sl);
            }

            lastCsvReload = writeTime;
            Print("🔄 CSV loaded | Signals count = {0}", signals.Count);
        }

        // ================= MAIN LOOP =================
        protected override void OnTick()
        {
            // Print("⏱ ServerTime = {0}", Server.Time);

            // Daily CSV reload
            if (Server.Time.Date != lastCsvReload.Date)
                LoadCsv();

            foreach (var sig in signals.Values.Where(s => !s.IsTriggered))
            {
                // Activation check
                if (!sig.IsActive && Server.Time >= sig.ActivateTime)
                {
                    Print("🟢 Signal ACTIVATED | ID={0} | Now={1} | ActivateTime={2}",
                        sig.Id, Server.Time, sig.ActivateTime);

                    sig.IsActive = true;
                    DrawSignalLine(sig);
                }

                if (!sig.IsActive)
                {
                    // Print("⏳ Waiting | ID={0} | Now={1} | ActivateTime={2}",
                    //     sig.Id, Server.Time, sig.ActivateTime);
                    continue;
                }

                // Print("📉 PriceCheck | ID={0} | Type={1} | Bid={2} | Ask={3} | Entry={4}",
                //     sig.Id, sig.Type, Symbol.Bid, Symbol.Ask, sig.Price);

                bool touched =
                    sig.Type == TradeType.Buy
                        ? Symbol.Ask <= sig.Price
                        : Symbol.Bid >= sig.Price;

                if (!touched)
                {
                    // Print("❌ Not Touched | ID={0}", sig.Id);
                    continue;
                }

                ExecuteSignal(sig);
            }

            HandleBreakeven();
        }

        // ================= EXECUTION =================
        private void ExecuteSignal(Signal sig)
        {
            sig.IsTriggered = true;
            RemoveSignalLine(sig);

            double volume = Symbol.QuantityToVolumeInUnits(currentLot);
            double tpPips = sig.StopLossPips * TpMultiplier;
            lastTradeSLPips = sig.StopLossPips;

            ExecuteMarketOrder(
                sig.Type,
                SymbolName,
                volume,
                sig.Id,
                sig.StopLossPips,
                tpPips
            );

            tradedCount++;

            Print("🚀 EXECUTED | ID={0} | Lot={1} | SL={2}",
                sig.Id, currentLot, sig.StopLossPips);
        }

        // ================= BREAKEVEN =================
        private void HandleBreakeven()
        {
            if (!UseBreakeven)
                return;

            var pos = Positions.FirstOrDefault(p => p.Label.StartsWith("20"));
            if (pos == null)
                return;

            double tpPips = lastTradeSLPips * TpMultiplier;

            if (pos.Pips >= tpPips / 2 && pos.StopLoss != pos.EntryPrice)
            {
                ModifyPosition(pos, pos.EntryPrice, pos.TakeProfit);
                breakevenActivated = true;
                Print("🟡 BE Activated | Position={0}", pos.Label);
            }
        }

        // ================= POSITION CLOSED =================
        private void OnPositionClosed(PositionClosedEventArgs e)
        {
            var pos = e.Position;

            if (pos.GrossProfit > 0)
            {
                winCount++;
                lastResult = "Profit";
                currentLot *= MultiplyBy;
            }
            else if (pos.GrossProfit < 0)
            {
                if (breakevenActivated)
                {
                    lastResult = "Breakeven";
                }
                else
                {
                    lossCount++;
                    lastResult = "Loss";
                    currentLot /= MultiplyBy;
                    if (currentLot < BaseLotSize)
                        currentLot = BaseLotSize;
                }
            }
            else
            {
                lastResult = "Breakeven";
            }

            breakevenActivated = false;
            UpdateGUI();

            Print("📊 CLOSE | Result={0} | NextLot={1}", lastResult, currentLot);
        }

        // ================= GUI =================
        private void UpdateGUI()
        {
            Chart.DrawStaticText(
                GUI_ID,
                $"Manual Signal Rag2Rich\n" +
                $"----------------------\n" +
                $"Trades     : {tradedCount}\n" +
                $"Wins       : {winCount}\n" +
                $"Losses     : {lossCount}\n" +
                $"Last Result: {lastResult}\n" +
                $"Next Lot   : {currentLot}",
                VerticalAlignment.Top,
                HorizontalAlignment.Left,
                Color.White
            );
        }

        // ================= CHART LINES =================
        private void DrawSignalLine(Signal sig)
        {
            Chart.DrawHorizontalLine(
                sig.Id,
                sig.Price,
                sig.Type == TradeType.Buy ? Color.Green : Color.Red,
                2,
                LineStyle.Solid
            );
        }

        private void RemoveSignalLine(Signal sig)
        {
            Chart.RemoveObject(sig.Id);
        }

        // ================= STOP =================
        protected override void OnStop()
        {
            UpdateGUI();
            Print("🛑 Bot stopped");
        }
    }
}
