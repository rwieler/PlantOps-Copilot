# CAPPER-04 Screw Capper Manual

## Overview

The capper screws caps onto filled bottles. A friction clutch in each head limits the closing torque.

## Normal operating values

| Signal | Normal range |
|---|---|
| closing_torque | 1.8 to 2.0 Nm |
| torque_deviation | 0.05 to 0.10 Nm |
| clutch_temperature | 38 to 44 degC |

## CAP-302 Closing torque variation above limit

The average torque can look normal while single bottles are too loose or too tight. Check torque_deviation and not only closing_torque.

- High deviation with a clutch above 55 degC points to a worn torque clutch that slips.
- High deviation with a normal clutch temperature points to caps out of tolerance, for example after a new cap lot.
- A stable torque that is too high or too low points to a wrong setpoint.

Adjusting the setpoint does not repair a worn clutch: the variation returns after a short time.

## Replacing the torque clutch

1. Stop the capper and lock out the drive.
2. Let the clutch cool down below 40 degC.
3. Replace the friction discs as a complete set.
4. Calibrate the torque with the test bottle and check 10 bottles.

## Quality checks

Measure the opening torque of 5 bottles per hour. Hold the bottles produced since the last good check when CAP-302 is active.
