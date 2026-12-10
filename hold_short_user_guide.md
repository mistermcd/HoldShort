# Hold Short — Complete User Guide

**Hold Short** is a *Cities: Skylines* air traffic control mod that prevents aircraft from clipping through one another on active runways and taxiways. It manages runway reservations, taxiway hold-short crossings, and four-waypoint go-around patterns across both **Airports DLC** layouts (single runways and complex Anarchy-assisted intersecting layouts) and **regular (vanilla) airports**.

---

## 1. Core Features & Standalone Design

Every major feature in **Hold Short** is **standalone** and can be toggled independently in the mod's Options menu so you can tailor behavior to your city and airport designs:

1. **Master Mod Toggle (`Enable Mod`):**
   - Turns the entire mod on or off.
   - **Emergency / Live Reset:** If traffic ever gets out of hand (for instance, after major live road/taxiway edits with Move It or Anarchy), toggle **Enable Mod** **OFF** and back **ON** in Options. This clears all tracked reservations, holds, and aircraft state so the mod remaps your airport cleanly. *(Note: Expect a brief moment of chaos as currently queued planes resume moving simultaneously, after which traffic will sort itself out naturally.)*
2. **Hold-Short Detection at DLC Airports (`Enable Hold Short Detection at DLC Airports`):**
   - Standalone feature that detects mapped hold-short markers (`661138420`) along taxiways crossing DLC runways.
   - Grants exclusive **Crossing Reservations** and smoothly holds conflicting taxiing planes before the marker until the runway is clear.
3. **Runway Reservations at DLC Airports (`Enable Runway Reservations at DLC Airports`):**
   - Standalone feature that locks a runway—and any intersecting runways connected to it—for an aircraft taking off or landing.
   - Holds departing aircraft at the runway entry taxiway when the runway group is occupied or when a landing aircraft has priority on final approach.
4. **Go-Arounds at DLC Airports (`Enable Go Arounds at DLC Airports`):**
   - Works alongside DLC Runway Reservations: if a landing aircraft cannot obtain a reservation for its target or intersecting runway, it aborts the touchdown and flies a four-waypoint go-around pattern before re-entering the approach.
5. **Go-Arounds at Regular (Vanilla) Airports (`Enable Go Arounds at regular airports`):**
   - Standalone feature dedicated strictly to regular (non-DLC) airports.
   - **Vanilla is just go-arounds:** Vanilla airports do not use hold-short markers, entry taxiways, or runway reservation locks. Instead, the mod scans the forward approach corridor and altitude above regular airports for conflicting aircraft ahead and sends landing aircraft into a go-around pattern when a conflict is detected.

---

## 2. Settings & Tunable Parameters

All settings can be adjusted live in **Options → Hold Short** and saved with the **Save** button (`HoldShortConfig.xml`):

- **Go Around Pattern (`Left` / `Right`):** Selects left-hand or right-hand traffic patterns for go-arounds at both DLC and regular airports (default: `Left`).
- **Go Around Climbout Distance (`500m` – `1500m`, default `1000m`):** Distance an aircraft climbs along runway heading at a 12° pitch to **Waypoint #1** before turning abeam.
- **Go Around Pattern Width (`250m` – `750m`, default `350m`):** Base lateral offset abeam the runway for **Waypoints #2 and #3** (includes +/- 15% natural variance per go-around so multiple planes do not fly identical rails).
- **Go Around Maximum Attempts (`1` – `5`, default `3`):** Maximum consecutive go-arounds before a DLC plane forces a runway reservation after Waypoint #4, or a vanilla plane hands back to standard game AI.
- **Go Around Detection Range (`200m` – `1200m`, default `600m`):** Forward corridor scan distance for detecting conflicting traffic at regular (vanilla) airports.
- **Hold-Short Trigger Distance (`20m` – `96m`, default `48m`):** How close a taxiing aircraft must get to a hold-short marker before requesting crossing ownership.
- **Hold Short Stop Offset (`5m` – `48m`, default `24m`):** Stopping distance before the hold-short marker so noses and wings stay well clear of the runway edge (increase this for widebody aircraft like 747s or A380s).
- **Enable Live Debug Logging:** Prints airport mapping reports, reservation grants/denials, crossing holds, and go-around waypoint transitions to `output_log.txt`.
- **Reset Defaults:** Restores all sliders and toggles to recommended defaults, saves the config, and resets live mod state.

---

## 3. Best Practices by Airport Layout

### Complex Intersecting DLC Layouts (Anarchy-Assisted)
- **Use Distinct One-Way Runways:** Build each runway cleanly with Airport Area Runways so the mod can map each runway's travel direction (`TravelDirXZ`), entry node, and intersections.
- **Place Hold-Short Markers (`661138420`) on Every Crossing Taxiway:** Place the required Workshop marker (`661138420`) on taxiway segments approaching any runway crossing, positioned outside the runway centerline width (`~28m+` from centerline).
- **Tune Stop Offset for Widebodies:** If large aircraft overhang the runway edge while waiting at a marker, increase **Hold Short Stop Offset** (`28m`–`36m`) and **Hold-Short Trigger Distance** (`56m`–`72m`).
- **Allow Adequate Entry Taxiway Length:** Ensure departing aircraft approach the runway entry node via a clean taxiway segment so the mod detects the **Hold Short Entry Taxiway** before the plane enters the runway surface.
- **Avoid Mid-Runway Node Sprawl:** Keep runway intersections clean without unnecessary overlapping duplicate segments so intersection coordinates map accurately.
- **Reset After Editing:** Whenever you move, add, or delete runways, taxiways, or markers with Move It / Anarchy, toggle **Enable Mod OFF → ON** in Options to rebuild the airport map.

### Single-Runway DLC Layouts
- **With Crossing Taxiways:** Place hold-short markers (`661138420`) on any taxiway that crosses the single runway. Takeoff and landing planes will automatically claim the Crossing Reservation so taxiing planes hold short until the runway operation passes the final marker.
- **Without Crossing Taxiways:** You can leave **Enable Runway Reservations** and **Enable Go Arounds at DLC Airports** enabled while keeping **Hold-Short Detection** on or off. Single runways without intersections automatically release reservations at the **1/2 midpoint** of the runway for faster departure/arrival throughput.

### Regular (Vanilla) Airports
- **No Markers Needed:** Vanilla airports do not require asset `661138420` or DLC Airport Areas.
- **Tune Detection Range:** Adjust **Go Around Detection Range** (`400m`–`800m` works well for most vanilla airports) depending on how busy your arrival stream is.
- **Set Pattern Side for Terrain/Airspace:** Choose **Left** or **Right** pattern so go-around climbs steer away from mountains or neighboring runways.

---

## 4. How Scenarios Work Step-by-Step

### A. Landing on an Intersecting Runway Group (DLC)
1. **Approach & Request:** On approach to a DLC runway that intersects one or more other runways, the aircraft requests clearance for its primary runway **and all connected intersecting runways** (the Runway Group).
2. **Clearance Granted (One Owner Only):** If the entire group is free on a first-come, first-served basis, the landing aircraft becomes the **sole owner** of both the **Runway Reservation** (for the whole group) and the **Crossing Reservation** (for its primary runway).
3. **Traffic Held:** Any aircraft waiting to take off on the primary or intersecting runways is held at its entry taxiway, and any taxiing aircraft approaching hold-short markers on the active runway holds short.
4. **Release:** As the landing aircraft rolls out and passes the **final runway intersection** along its runway (or exits the landing state), the group **Runway Reservation** releases so intersecting operations can resume immediately. Its **Crossing Reservation** releases once it passes the final hold-short marker or clears the landing state.

### B. Landing on a Single Runway (DLC)
1. **Approach & Request:** The aircraft requests a reservation for the single runway.
2. **Clearance Granted / Denied:** If occupied, the aircraft executes a four-waypoint go-around. If free, it reserves the runway (plus a Crossing Reservation if the runway has protected markers).
3. **1/2 Midpoint Release:** Because there are no intersecting runways, the mod releases the **Runway Reservation** as soon as the aircraft passes the **midpoint (`1/2`)** of the runway during rollout—allowing the next departing aircraft to line up promptly while the landed plane finishes rolling to its exit taxiway.

### C. Landing at a Regular (Vanilla) Airport
1. **Corridor Scan:** When a landing plane descends into the active AGL check window (`5m`–`105m` above target runway elevation), the mod scans ahead along its flight path up to **Go Around Detection Range**.
2. **Clear Corridor:** If no aircraft is ahead in the runway corridor or waiting near the runway exit, the plane continues and lands normally.
3. **Conflict Detected → Go-Around:** If another aircraft is ahead on short final, rolling out, or waiting near the exit, the landing aircraft aborts its approach and flies the four-waypoint go-around pattern (**Waypoint #1** 12° climbout → **Waypoint #2** abeam turn → **Waypoint #3** downwind → **Waypoint #4** 15° glideslope entry) before re-entering final approach. If it hits **Go Around Maximum Attempts**, it returns to standard game AI.

### D. Takeoff on an Intersecting Runway Group (DLC)
1. **Entry Taxiway Detection:** As a departing aircraft enters the **Hold Short Entry Taxiway** leading onto the runway's entry node, it requests takeoff clearance for its primary runway and all intersecting runways.
2. **Priority Check & Hold:** Even if the runway surface is empty, the mod checks whether a landing aircraft is already on final approach for that runway. If a landing plane has priority—or if any runway in the group is locked—the departing aircraft stops smoothly and holds in place at the entry taxiway.
3. **Clearance & Rollout:** Once the group is clear, the departing plane receives both the **Runway Reservation** and **Crossing Reservation** and begins its takeoff roll.
4. **Release:** The **Crossing Reservation** releases once the plane passes the final hold-short marker (or at wheels-up), and the group **Runway Reservation** releases once it passes the **final intersection** or achieves wheels-up (`TakingOff` flag).

### E. Takeoff on a Single Runway (DLC)
1. **Entry Taxiway Detection:** Entering the runway's **Hold Short Entry Taxiway** triggers a reservation request for the single runway (checking for landing traffic on final approach).
2. **Hold or Roll:** If blocked, the aircraft holds cleanly before entering the runway; if clear, it claims the Runway Reservation (and Crossing Reservation if markers exist) and accelerates.
3. **Release:** The reservation releases once the aircraft passes the **1/2 midpoint** of the single runway or lifts off (`TakingOff` flag set).

### F. Crossing a Single Runway While Taxiing (DLC)
1. **Marker Proximity:** As a taxiing aircraft approaches within **Hold-Short Trigger Distance** of a mapped hold-short marker (`661138420`) whose path crosses a runway, it requests a **Crossing Reservation** for that runway (it does **not** request a full Runway Reservation).
2. **Conflict Hold:** If a departing, landing, or another crossing aircraft currently owns the Crossing Reservation for that runway, the taxiing plane decelerates and locks smoothly in place at **Hold Short Stop Offset** before the marker.
3. **Cleared to Cross & Release:** Once the runway owner finishes its operation and releases the Crossing Reservation, the waiting taxiing aircraft claims the Crossing Reservation, crosses the runway, and automatically releases it once clear of the runway corridor/past the marker.

### G. Crossing an Intersecting Runway Group While Taxiing (DLC)
1. **Independent Per-Runway Crossing Ownership:** Crossing reservations are tracked per protected runway. Multiple crossing taxiways along a runway are supported, and only **one aircraft** may hold the Crossing Reservation for a given runway at a time.
2. **Sequential Multi-Runway Crossings:** If a taxi route crosses two intersecting runways sequentially, the aircraft requests and clears the Crossing Reservation at the first runway's hold-short marker, releases it upon clearing that runway, and then repeats the check at the next runway's hold-short marker—ensuring it never stops stranded in the middle of an active runway intersection.

---

## 5. Glossary

- **Runway Reservation:** An exclusive operational lock on a primary runway and all connected intersecting runways (a Runway Group) granted to a single departing or landing aircraft on a first-come, first-served basis. Prevents any other aircraft from landing, taking off, or entering conflicting runways until released.
- **Crossing Reservation:** An exclusive per-runway permission required to cross a marker-protected runway. Aircraft granted takeoff or landing clearance automatically receive both a **Runway Reservation** and a **Crossing Reservation**; taxiing aircraft crossing a runway receive **only** a Crossing Reservation.
- **Hold Short Marker:** Steam Workshop asset **`661138420`**, placed along taxiways prior to runway crossings. The mod snaps and caches these markers at level load to associate each crossing point with its protected runway and enforce stop positions.
- **Hold Short Entry Taxiway:** The mapped taxiway segment(s) directly connected to a DLC runway's entry node where departing aircraft enter the runway. Entering this segment triggers takeoff clearance checks and serves as the holding point if takeoff clearance is denied.
- **Go Arounds:** An aborted landing procedure triggered when a DLC runway reservation is unavailable or when conflicting traffic is detected in a regular (vanilla) airport's landing corridor. The aircraft climbs out along runway heading at 12° (**Waypoint #1**), turns abeam (**Waypoint #2**), flies a downwind leg (**Waypoint #3**), and aligns onto a 15° glideslope entry (**Waypoint #4**) for another landing attempt.