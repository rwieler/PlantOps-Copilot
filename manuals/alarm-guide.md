# Line Alarm Guide

## Alarm severities

- **Critical:** risk to people or serious damage. Stop work in the area and call the shift lead.
- **High:** the machine has stopped or its product is out of specification. Act now.
- **Medium:** a value left its normal range. Investigate during the shift.
- **Low:** information only.

## Finding the origin of a line stop

The line runs in this order: DEPAL-01, RINSER-02, CONV-01, FILLER-03, CAPPER-04, LABELER-05, PACKER-06.

When one machine faults, the machines after it become Starved because no bottles arrive, and the machines before it become Blocked because bottles have nowhere to go. A Starved or Blocked machine is usually healthy. Look for the machine in the Faulted state, or for the one that stopped first in the event history.

The most severe alarm is not always the origin. A starved machine can raise a High alarm while the faulty machine upstream shows only a Medium one.

## Reading measurements of a stopped machine

A machine that is not Running sends no new samples. Its readings date from the moment it stopped, so check their timestamps before comparing machines.

## Alarms that are already cleared

An alarm that was raised and cleared stays in the event history. Treat it as related only when its time and machine match the current problem.

## Resetting an alarm

Reset an alarm only after removing its cause. If the same alarm returns after two resets, stop resetting and investigate.
