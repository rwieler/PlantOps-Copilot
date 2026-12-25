# FILLER-03 Rotary Filler Manual

## Overview

The rotary filler takes rinsed bottles from conveyor CONV-01 and fills each one with 500 ml. Product passes through an inline filter before it reaches the filling valves.

## Normal operating values

| Signal | Normal range |
|---|---|
| fill_volume | 497 to 503 ml |
| product_pressure | 2.3 to 2.5 bar |
| filter_differential_pressure | 0.2 to 0.4 bar |
| infeed_bottle_count | 35 to 45 bottles |

## FIL-101 Fill volume below lower limit

The machine stops when bottles are filled below the lower limit. Compare the readings to find the cause:

- Differential pressure across the filter above 1.0 bar together with falling product pressure points to a clogged product filter.
- Low product pressure with a normal differential pressure points to the product supply, not to the filter.
- Low volume with both pressures normal points to worn filling valves or a wrong volume setpoint.

## FIL-103 Product pressure below setpoint

Product pressure fell below 1.9 bar. Check the differential pressure of the filter first. This alarm often appears before FIL-101.

## FIL-110 No bottles at infeed

The filler is waiting for bottles. This is rarely a fault of the filler, and resetting it does not help. Check whether CONV-01 is running and then follow the line upstream.

## Replacing the product filter

1. Stop the filler and isolate the product supply.
2. Release the pressure and confirm that the gauge reads zero.
3. Replace the filter element and the housing seal.
4. Restore the supply and confirm a differential pressure between 0.2 and 0.4 bar.
5. Check the volume of the first 20 bottles.
