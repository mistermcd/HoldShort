Have you ever watched three 747s stack up on a single runway at the same time in *Cities: Skylines*, taxiing right through each other or touching down on top of an aircraft still rolling out? **Hold Short** brings real air traffic control—or at least a dedicated, hardworking tower trying its best—to your airports.

### ✈️ What Hold Short Does
* **Complex Layouts & Crossing Taxiways:** Supports single runways, intersecting runways, and taxiways that cross active runways at Airports DLC layouts, as well as landing corridor checks at regular (vanilla) airports.
* **No More Landing on Top of Each Other:** Prevents landing aircraft from touching down onto an occupied runway or crossing path by reserving runways and directing conflicting aircraft to perform go-arounds instead.
* **Toggleable Features & Tunable Parameters:** Enable or disable hold-short detection, runway reservations, DLC go-arounds, or regular airport go-arounds independently, and adjust hold-short trigger distances, stop offsets (great for larger widebody aircraft), go-around climbout distance, pattern width (+/- 15% natural variance), left- or right-hand patterns, detection range, and maximum go-around attempts.
* **Required Workshop Asset:** Requires Steam Workshop hold-short marker asset **661138420** placed along taxiways so the mod can map hold-short crossing points and protect active runways.

### ❓ How the Runway Reservation System Works
* **Acquiring a Reservation:** An aircraft requests clearance for its target runway and any intersecting runways before taking off or landing. If those runways are available, the mod reserves the runway group for that aircraft so no other aircraft takes off, lands, or conflicts with that departure/arrival flow.
* **Releasing a Reservation:** A reservation stays active until the aircraft completes its critical runway phase—such as when the `TakingOff` flag is set on departure, when a landing rollout exits the runway/landing state, when an aircraft passes the midpoint on a non-intersecting single runway, or when it clears the final runway intersection.

### ❓ How Go-Arounds Work (DLC & Regular Airports)
* **DLC Airports:** When a landing aircraft cannot reserve its target or crossing runway, it aborts the touchdown and flies a four-waypoint go-around pattern (a 12-degree climbout along runway heading, an abeam turn, a downwind leg, and a turn onto a 15-degree glideslope approach) before re-entering the landing approach.
* **Regular (Vanilla) Airports:** Monitors the forward approach corridor and altitude above regular airports for conflicting traffic ahead, sending landing aircraft around using the same four-waypoint left- or right-hand pattern when a conflict is detected.

### Fallback & Failsafe Note
To keep simulation traffic moving reliably without permanent lockups, the mod includes failsafes that return aircraft to standard game AI or perform an unreserved forced landing if maximum go-around attempts are reached or if a hold/reservation times out. These failsafes protect overall air traffic flow, though forced landings or game AI handoffs can occasionally produce visual overlaps in busy scenes.

### 💻 Source Code
View the source code and contribute on GitHub: [github.com/mistermcd/holdshort](https://github.com/mistermcd/holdshort)