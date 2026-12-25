# RINSER-02 Bottle Rinser Manual

## Overview

The rinser turns bottles upside down and rinses them with treated water. A centrifugal pump feeds the spray nozzles through an inlet strainer.

## Normal operating values

| Signal | Normal range |
|---|---|
| water_pressure | 2.8 to 3.2 bar |
| pump_inlet_pressure | 0.5 to 0.7 bar |
| pump_vibration | 1.5 to 2.2 mm/s |

## RIN-201 Rinse water pressure low

The machine stops because bottles would not be rinsed properly. Compare the readings:

- Inlet pressure below 0.3 bar with high vibration and a rattling noise points to pump cavitation.
- Normal inlet pressure and normal vibration point to worn or missing spray nozzles.
- Normal inlet pressure with high vibration points to a damaged impeller or bearing.

## RIN-203 Pump vibration above limit

Vibration is above 4.5 mm/s. Check the inlet pressure before opening the pump, since a pump that lacks water at its inlet also vibrates.

## Pump cavitation

Vapour bubbles form when the pressure at the pump inlet is too low, and they damage the impeller when they collapse. Typical causes are a blocked inlet strainer, a partly closed suction valve or a low water level in the supply tank.

1. Stop the pump. Running it longer increases the damage.
2. Check that the suction valve is fully open.
3. Clean the inlet strainer.
4. Check the level of the supply tank.
5. Restart and confirm an inlet pressure above 0.5 bar.
