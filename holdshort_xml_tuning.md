# Hold Short XML Tuning Guide

Configuration file:

```text
%LOCALAPPDATA%\Colossal Order\Cities_Skylines\HoldShortConfig.xml
```

## Important usage notes

- Use the in-game UI for settings exposed by sliders, checkboxes, and dropdowns. Do not edit those UI-managed values directly in the XML file.
- The remaining XML values are advanced fine-tuning options. Change them carefully and test one value at a time.
- Values are loaded when the mod loads the city. Restart or reload the city after editing the XML.
- The mod clamps values to safe operating ranges when loading and saving.
- If a change causes undesirable behavior, use **Reset Defaults** in the UI. This restores every configuration value and saves the defaults back to the XML file.
- Clicking **Save** writes the in-memory configuration back to the XML file. An XML file edited while the game is running can be overwritten by the in-memory values when Save is clicked.

## UI-managed settings

Use the UI for these values:

| XML field | UI control | Effect |
|---|---|---|
| `EnableMod` | Enable Mod | Enables or disables the mod. |
| `EnableTaxiwayCrossingHold` | Enable Hold Short Detection at DLC Airports | Enables marker-based taxiway crossing reservations and holds. |
| `EnableRunwayReservations` | Enable Runway Reservations at DLC Airports | Enables runway reservations for landing and takeoff aircraft. |
| `EnableGoArounds` | Enable Go-Arounds at DLC Airports | Enables DLC landing go-arounds when reservations are unavailable. |
| `EnableVanillaGoArounds` | Enable Go-Arounds at Vanilla Airports | Enables conflict monitoring and go-arounds at non-DLC airports. |
| `GoAroundPattern` | Go Around Pattern | Selects the left- or right-hand racetrack pattern. |
| `GoAroundClimboutDistance` | Go Around Climbout Distance | Distance from the go-around start position to Waypoint 1 along runway heading while climbing. |
| `GoAroundPatternWidth` | Go Around Pattern Width | Base lateral width of the go-around racetrack. A 15% variance is applied to the pattern width. |
| `MaxGoAroundAttempts` | Go Around Maximum Attempts | Number of denied DLC landing attempts before maximum-attempt handling. |
| `VanillaGoAroundDetectionRange` | Go Around Detection Range | Forward range used to detect conflicts at vanilla airports. |
| `HoldShortDistance` | Hold-Short Trigger Distance | Distance from a mapped hold-short marker at which a taxiing aircraft requests crossing clearance. |
| `HoldShortStopOffset` | Hold Short Stop Offset | Desired stopping distance before a hold-short marker. |
| `EnableDebugLogging` | Enable Live Debug Logging | Enables detailed diagnostic and aircraft-event logging. |

## Advanced fine-tuning values

These values are not exposed in the current UI. They are intended for careful XML tuning.

### Taxiing, braking, and hold behavior

| XML field | Default | Allowed range | Effect |
|---|---:|---:|---|
| `MaxTaxiSpeed` | `18.0` | `1–100` | Speed threshold used to distinguish taxiing/rollout behavior from faster aircraft movement. |
| `StopAnchorSpeedThreshold` | `0.20` | `0.01–5` | Speed at which an aircraft that is already nearly stopped can be anchored immediately. Normal braking follows the calculated deceleration trajectory rather than waiting for repeated live-speed checks. |
| `SmoothDecelBase` | `1.8` | `0–20` | Base component of the fixed braking trajectory captured when the hold begins. Higher values shorten the smooth stopping distance. |
| `SmoothDecelLinear` | `0.20` | `0–2` | Speed-proportional component of the fixed braking trajectory. Higher values increase deceleration at higher initial speeds and shorten the stopping distance. |
| `LandedGateStopSeconds` | `30.0` | `0–300` | Time a landed aircraft must remain stationary away from runway areas before its landing cycle can be reset. |

### Reservation and crossing timing

| XML field | Default | Allowed range | Effect |
|---|---:|---:|---|
| `MaxTakeoffReservationHoldSeconds` | `60.0` | `5–600` | Failsafe duration for a takeoff reservation held by an aircraft that has stopped progressing. |
| `PerVehicleHoldAuditIntervalSeconds` | `1.0` | `0.1–10` | Interval between audits of aircraft held by the mod. |
| `MaxStuckHoldSeconds` | `60.0` | `5–600` | Maximum hold age before the stuck-aircraft audit releases control back to game AI. |
| `CrossingCompletionClearDistance` | `36.0` | `1–200` | Distance used to determine when a taxiing aircraft has cleared a runway after crossing. |

### Runway, intersection, and marker geometry

| XML field | Default | Allowed range | Effect |
|---|---:|---:|---|
| `RunwayCenterlineHalfWidth` | `28.0` | `1–100` | Half-width used by runway proximity and runway-position checks. |
| `IntersectionPassRadiusMeters` | `14.0` | `1–100` | Radius around a mapped runway intersection used to detect intersection passage. |
| `MinRunwayTravelAlignmentDot` | `0.55` | `-1–1` | Minimum directional alignment used by runway travel checks. Higher values require closer alignment. |
| `FinalMarkerPassBufferMeters` | `28.0` | `0–100` | Forward tolerance used when determining that an aircraft has passed its final protected hold-short marker. |

Marker association also uses a built-in 48 m default association distance plus a 20 m allowance. Markers farther than the supported association range are reported as orphan markers in the airport mapping report.

### Vanilla-airport monitoring geometry

| XML field | Default | Allowed range | Effect |
|---|---:|---:|---|
| `VanillaCorridorHalfWidth` | `14.0` | `1–200` | Half-width of the projected landing conflict corridor. |
| `VanillaSameOrLowerAltitudeMargin` | `1.5` | `0–20` | Altitude margin used when classifying another aircraft as at or below the monitored approach. |
| `VanillaExitWaitElevationTolerance` | `4.0` | `0–50` | Elevation tolerance for aircraft waiting near a vanilla runway exit. |
| `VanillaMinCheckAgl` | `5.0` | `0–100` | Minimum above-ground height for vanilla landing-corridor checks. |
| `VanillaTriggerAglTarget` | `80.0` | `1–500` | Target AGL used when projecting or evaluating vanilla approach checks. |
| `VanillaMaxCheckAgl` | `105.0` | `1–1000` | Maximum above-ground height for vanilla landing-corridor checks. |
| `VanillaMapBoundaryLimit` | `8200.0` | `1000–20000` | Playable-map boundary used when deciding whether aircraft are eligible for processing. |

### Go-around geometry and timing

| XML field | Default | Allowed range | Effect |
|---|---:|---:|---|
| `ClimbPitchDeg` | `12.0` | `0–45` | Climb angle used to project Waypoint 1 along runway heading. |
| `GlideslopeAngleDeg` | `15.0` | `1–45` | Angle used to project the final approach/glideslope toward Waypoint 4. |
| `MinFinalApproachDistanceMeters` | `2500.0` | `100–10000` | Minimum final approach distance used when placing Waypoint 4. |
| `PatternVarianceRatio` | `0.15` | `0–1` | Random variance ratio applied to variable go-around pattern geometry. The normal default is 15%. |
| `WaypointArrivalRadiusMeters` | `140.0` | `10–1000` | Capture radius used when determining that an aircraft has reached a go-around waypoint. |
| `MaxGoAroundTotalDurationSeconds` | `180.0` | `10–600` | Maximum duration of a mod-controlled go-around before fallback handling is applied. |

## Reservation behavior reminder

- A taxiing aircraft crossing a runway needs only a crossing reservation for the protected primary runway.
- A landing or takeoff aircraft needs both a runway reservation for the complete runway group and a crossing reservation for its primary runway.
- Runway reservations protect the primary runway and associated secondary/intersecting runways in the group.
- Crossing reservations are primary-runway-only and are controlled by `EnableTaxiwayCrossingHold`.
- Reservations are exclusive: they must be released before another aircraft can claim them.
