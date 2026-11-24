# cTrader Algos

Source code for my cTrader cBots (`Robots/`) and indicators (`Indicators/`). Each algo lives in its own folder with a `.sln`, a `.csproj` and the `.cs` source. Compiled `.algo` files and build output are not tracked.

## cBots (`Robots/`)

| cBot | Description |
|---|---|
| BasicBuyGrid (`BasicBuyGrid.cs`) | Opens a buy with a fixed TP, then moves the stop loss to breakeven once price has covered half the TP distance. |
| icarus | Dual buy/sell grid that adds positions every N pips up to a max count, closes each side on a basket profit target, and draws TP and "suicide" stop levels. |
| InverseTest | Rag-to-riches test bot: simple per-bar entry with fixed SL/TP, the lot is multiplied after each win (up to a max number of steps) and reset after a loss. |
| LondonBreakoutLadderMM | Builds the Asian session range, then at London open places stop orders at the range high and low (or limit orders to fade them when inverted), with a capped lot ladder. |
| ManualSignalRag2Rich | Reads trade signals from a CSV file, enters when price touches the signal level after its activation time, with lot multiplication, TP multiplier, optional breakeven and an on-chart panel. |
| RangeFollowing | Range grid: opens in the start direction, adds positions against the move every N pips, flips direction on take profit, and stops the engine at max orders; optional same-day auto restart. |
| RangeGridSimple | Base version of the range grid: adds losing-side positions every N pips, flips direction on TP, closes everything when max orders is hit. |
| RangeGridSimpleSessionFilter | The range grid restricted to a trading session window (default 22:00–03:00), closing out when the session ends. |
| remon-buyengine-simplified | Anchor-based buy-only grid that recovers losses by closing the worst losing buy together with just enough profitable buys ("digital SL"). |
| RemonBuySellEngineCombined | The same grid and digital-SL engine running buy and sell sides together. |
| RSI_inverse | Trades RSI crosses of the 50 level (with a buffer), one trade at a time with fixed SL/TP and a lot that resets after a set number of trades. |
| SNLavina | Martingale during London hours: enters in the direction of the previous candle, increases the lot after a loss and resets after a win, with step and lot caps. |
| SNLavinaOpposite | Linear grid recovery: adds fixed-lot positions every N pips against one direction and closes the basket at a dollar profit target. |
| SpreadADRGUI | Utility bot that shows the current/average spread and the day's range against the average daily range (ADR) in an on-chart panel. Does not trade. |
| TrendFollowing | Trend grid: adds positions as price moves in its favour, flips direction when the last trade hits its stop loss, with per-side max orders, SL statistics and chart lines. |
| TrendGridSimple | Base version of the trend grid: adds with the trend every N pips, flips on the last trade's stop loss, and stops at max orders. |
| winMath100 | Places a symmetric ladder of buy-stop and sell-stop orders around the price with lot size growing per level, and restarts the grid once all positions are closed; shows virtual TP/SL in a panel. |

## Indicators (`Indicators/`)

| Indicator | Description |
|---|---|
| DailyPOC | Builds a volume profile for each day and draws that day's point of control (POC) as a horizontal line over a set number of past days. |
| GridLines | Draws a manual grid of horizontal lines every N pips around a draggable center price. |
| RSI-arrow | Plots up/down arrows when RSI crosses 50 and price agrees with a moving average filter, and draws the MA. |
| Sample Alligator | cTrader sample: Bill Williams Alligator (jaws, teeth, lips). |
| Sample Bears Power | cTrader sample: Bears Power histogram (low minus a moving average). |
| Sample Bulls Power | cTrader sample: Bulls Power histogram (high minus a moving average). |
| Sample DeMarker | cTrader sample: DeMarker oscillator. |
| Sample EMA | cTrader sample: exponential moving average. |
| Sample Envelopes Cloud | cTrader sample: moving-average envelopes with a shaded cloud between the bands. |
| Sample Price Channels | cTrader sample: price (Donchian) channel with upper, lower and center lines. |
| Sample Reference SMA | cTrader sample: shows how to reference another indicator (Sample SMA) from code. |
| Sample SMA | cTrader sample: simple moving average. |
| Sample Standard Deviation | cTrader sample: standard deviation of a source around its moving average. |

## Not included

These exist only as compiled `.algo` files with no source code, so they are not in the repository: `ClusterDelta Market Profile` (indicator), `RangeDualGrid`, `RangeEarlyMorningRag2Riches`, `RangeGridRag2Riches`, `remonEA` (cBots).
