Have you ever watched three 747s stack up on a single runway at the same time in *Cities: Skylines*, taxiing right through each other or touching down on top of an aircraft still rolling out? **Hold Short** brings real air traffic control—or at least a dedicated, hardworking tower trying its best—to your airports.

### ✈️ What Hold Short Does

* **Complex & Vanilla layouts:** Supports single runways, intersecting runways, and taxiways that cross active runways at Airports DLC layouts, as well as landing corridor checks at regular (vanilla) airports.

* **No More Landing on Top of Each Other:** Prevents landing aircraft from touching down onto an occupied runway or crossing path by reserving runways and directing conflicting aircraft to perform go-arounds instead.

* **Toggleable Features & Tunable Parameters:** Enable or disable hold-short detection, runway reservations, DLC go-arounds, or regular airport go-arounds independently, and adjust hold-short trigger distances, stop offsets (great for larger widebody aircraft), go-around climbout distance, pattern width (+/- 15% natural variance), left- or right-hand patterns, detection range, and maximum go-around attempts.

* **Required Workshop Asset:** Requires Steam Workshop hold-short marker asset **661138420** placed along taxiways so the mod can map hold-short crossing points and protect active runways.

### 🗺️ Supported Scenarios

* **Airports DLC Airports Built Using Anarchy Tools Where Runways Cross Each Other:** Coordinates intersecting runways as a group so arrivals, departures, and crossing traffic do not conflict across overlapping runway paths.

* **Taxiways Crossing Runways Using Hold-Short Markers:** Supports one or more crossing taxiways along a runway using mapped hold-short markers (**661138420**), holding conflicting taxiing aircraft smoothly until the crossing is clear.

* **Single Runway DLC Operations (With or Without Crossings):** Handles standard single-runway DLC operations whether taxiways cross the runway or not.

* **Vanilla Airports:** Monitors forward approach corridors and altitudes at regular non-DLC airports to detect conflicting aircraft ahead and trigger go-arounds when needed.

### ❓ How the Runway Reservation System Works

* **DLC Airports — One Owner Only:** Once an aircraft obtains a takeoff, landing, or crossing clearance, that aircraft owns the protected area of the runway.
  * A plane granted **takeoff or landing clearance** becomes the owner of **both a Runway Reservation and a Crossing Reservation**.
  * A plane granted **clearance to cross a runway while taxiing** does **not** get a Runway Reservation—only a **Crossing Reservation**.
  * **Only the owner of a Runway Reservation** can land or take off on that runway, and it holds traffic on intersecting runways until the Runway Reservation is released.
  * **Only the owner of a Crossing Reservation** can cross a runway, with support for **more than one crossing taxiway**.
  * **First-Come, First-Served & Max Go-Around Exception:** Reservations are granted on a first-come, first-served basis, with the exception of a plane that has reached the maximum number of go-arounds—those DLC planes will force a reservation to land, or if at a vanilla airport they will go back to normal game behavior (which can result in landing on top of another aircraft).

* **Acquiring a Reservation:** An aircraft requests clearance for its target runway and any intersecting runways before taking off or landing. If those runways are available on a first-come, first-served basis, the mod reserves the runway group for that aircraft so no other aircraft takes off, lands, or conflicts with that departure/arrival flow.

* **Releasing a Reservation:** A group runway reservation stays active until the aircraft clears the critical runway phase—including passing the final runway intersection on an intersecting runway group, passing the midpoint (`1/2`) on a non-intersecting single runway, or responding to takeoff (`TakingOff` flag) and landing (`Landing` flag) state changes as departures lift off or landings finish/exit.

### ❓ How the Crossing Reservation System Works

* **Acquiring a Crossing Reservation:** When a taxiing aircraft approaches a mapped hold-short marker (**661138420**) on a route crossing a runway—or when an aircraft is taking off or landing on a runway that has protected hold-short markers—it claims an exclusive crossing reservation for that marker's protected runway (supporting more than one crossing taxiway). If another aircraft already holds the crossing reservation, conflicting taxiing aircraft hold smoothly in place until the runway crossing clears.

* **Releasing a Crossing Reservation:** A crossing reservation is released once the taxiing aircraft crosses and clears the runway or passes past the final hold-short marker along the runway, or when runway takeoff/landing flag changes occur (such as `TakingOff` wheels-up or `Landing` flag clearing).

### ❓ How Go-Arounds Work (DLC & Regular Airports)

* **DLC Airports:** When a landing aircraft cannot reserve its target or crossing runway, it aborts the touchdown and flies a four-waypoint go-around pattern (a 12-degree climbout along runway heading, an abeam turn, a downwind leg, and a turn onto a 15-degree glideslope approach) before re-entering the landing approach.

* **Regular (Vanilla) Airports:** Monitors the forward approach corridor and altitude above regular airports for conflicting traffic ahead, sending landing aircraft around using the same four-waypoint left- or right-hand pattern when a conflict is detected.

### Fallback & Failsafe Note

To keep simulation traffic moving reliably without permanent lockups, the mod includes failsafes that return aircraft to standard game AI or perform an unreserved forced landing if maximum go-around attempts are reached or if a hold/reservation times out. These failsafes protect overall air traffic flow, though forced landings or game AI handoffs can occasionally produce visual overlaps in busy scenes.

### ✍️ Note from the Author

I originally built **Hold Short** to make a complex airport layout act more realistically instead of letting aircraft phase through one another or pile up on active runways. Over a few weeks of iterative testing and refinement across different scenarios—including regular vanilla airports, single DLC runways, and intersecting, Anarchy-assisted complex layouts—I tuned the reservation, crossing, and go-around logic until it felt solid enough to share.

### 💻 Source Code

View the source code and contribute on GitHub: [github.com/mistermcd/holdshort](https://github.com/mistermcd/holdshort)
