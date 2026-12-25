# CONV-01 Filler Infeed Conveyor Manual

## Overview

The conveyor carries rinsed bottles from RINSER-02 to FILLER-03. A single motor drives the belt.

## Normal operating values

| Signal | Normal range |
|---|---|
| motor_current | 3.8 to 4.6 A |
| belt_speed | 37 to 39 m/min |

## CNV-201 Drive overload

The motor draws too much current and the drive stops the belt to protect it.

- Current that rises while belt speed falls to zero within minutes points to an obstruction, such as a fallen bottle or broken glass between the belt and the side guides.
- Current that rises slowly over days with normal speed points to worn bearings or missing lubrication.

FILLER-03 raises FIL-110 shortly after the belt stops, because it runs out of bottles.

## Clearing an obstruction

1. Stop the conveyor and lock out the drive.
2. Remove fallen bottles and glass with a tool, never by hand.
3. Turn the belt manually and confirm that it moves freely.
4. Remove the lockout, restart, and confirm a motor current below 4.6 A.

## Lubrication

Lubricate the bearings every 500 operating hours. Do not lubricate the belt surface.
