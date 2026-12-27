guide-entry-exodrones = Exploration drones
research-technology-exploration-drones = Exploration Drones

exodrone-station = station
exodrone-slot-fuel = Fuel

exodrone-examine-slots = Free slots: { $free } of { $total }.
exodrone-examine-tools = Tools: { $tools }.
exodrone-examine-fuel = Launches left: { $uses }.

exodrone-verb-unload = Unload
exodrone-popup-forbidden = { CAPITALIZE(THE($item)) } cannot leave the station.
exodrone-popup-too-big = { CAPITALIZE(THE($item)) } is too big.
exodrone-popup-full = No free slots.
exodrone-popup-loaded = You put { THE($item) } in { THE($drone) }.
exodrone-popup-unloaded = You unload { THE($drone) }.
exodrone-popup-crash = { CAPITALIZE(THE($drone)) } falls from the sky!
exodrone-popup-contract-accepted = Contract accepted into the supply database.
exodrone-popup-contract-known = The station already has this contract.
exodrone-popup-contract-no-station = This console is not connected to any station.

## Tools

exodrone-tool-welder = welder
exodrone-tool-welder-description = Heavy duty welder.
exodrone-tool-translator = translator
exodrone-tool-translator-description = Powerful translation and data recording software.
exodrone-tool-laser = laser
exodrone-tool-laser-description = Multipurpose tool for combat and precise cutting.
exodrone-tool-multitool = multitool
exodrone-tool-multitool-description = Multipurpose electronics tool with a set of radiation and radio sensors.
exodrone-tool-drill = drill
exodrone-tool-drill-description = Sturdy drill, useful for mining.

## Trade goods

exodrone-good-power-cell = high-capacity power cell
exodrone-good-manipulator = manipulator (machine part)
exodrone-good-heart = heart
exodrone-good-liver = liver
exodrone-good-stomach = stomach
exodrone-good-eyes = eyes
exodrone-good-armor = armor vest
exodrone-good-jackboots = jackboots

## Log

exodrone-log-launched = Launched from { $start }, heading to: { $goal }.
exodrone-log-discovered = Discovered: { $site }, { $coordinates }.
exodrone-log-arrived = Arrived at: { $site }, { $coordinates }.
exodrone-log-landed = Landed on { $launcher }.
exodrone-log-crashed = No launcher to land on. Emergency landing { $place }.
exodrone-log-nothing-left = There is nothing of interest left here: { $site }.
exodrone-log-adventure = Encountered something interesting.
exodrone-log-trader = Encountered { $name } willing to trade { $gives } for { $wants }.
exodrone-log-trader-unknown = Encountered { $name }, but could not understand what they want without a translator.
exodrone-log-traded = Traded away: { $item }.
exodrone-log-acquired = Acquired: { $item }.
exodrone-log-abandoned = Abandoned { $item } due to lack of space.
exodrone-log-jettisoned = Jettisoned: { $item }.
exodrone-log-damaged = Sustained { $damage } damage.

## Encounters

exodrone-trader-description = You encounter { $name } willing to trade { $gives } for { $wants } (trades left: { $amount }).
exodrone-trader-description-unknown = You encounter { $name }, but cannot understand what they want without a translator.
exodrone-action-trade = Trade
exodrone-action-ignore = Ignore

## Status

exodrone-status-idle = Idle
exodrone-status-travel = Flying to: { $site }
exodrone-status-returning = Returning to the station
exodrone-status-exploring = Exploring: { $site }
exodrone-status-waiting = Waiting for a place to land
exodrone-status-working = Working...

exodrone-error-busy = The drone is busy
exodrone-error-no-launcher = The drone is not on a launcher
exodrone-error-no-power = The launcher has no power
exodrone-error-no-fuel = There is no fuel in the launcher
exodrone-error-forbidden = There is a forbidden item in the hold!

## Sites

exodrone-site-coordinates = ℓ:{ $longitude }°, b:{ $inclination }°
exodrone-site-unknown = Anomaly
exodrone-site-no-data = No data

## Drone console

exodrone-ui-title = Exploration drone control
exodrone-ui-signal-lost = SIGNAL LOST
exodrone-ui-confirm = Confirm
exodrone-ui-drones = Drones
exodrone-ui-no-drones = No drones found.
exodrone-ui-control = Control
exodrone-ui-controlled = Controlled elsewhere
exodrone-ui-release = End control
exodrone-ui-self-destruct = Self-destruct
exodrone-ui-self-destruct-confirm = Destroy the drone?
exodrone-ui-integrity = Integrity: { $current }/{ $max }
exodrone-ui-equipment = Hold and tools ({ $used }/{ $total })
exodrone-ui-tools = Tools
exodrone-ui-tools-locked = Tools can only be changed on the station.
exodrone-ui-jettison = Jettison
exodrone-ui-jettison-confirm = Jettison?
exodrone-ui-empty-hold = The hold is empty.
exodrone-ui-log = Log
exodrone-ui-travel = Destinations
exodrone-ui-return = Return to the station
exodrone-ui-fly = Fly ({ $time })
exodrone-ui-fly-no-time = Fly
exodrone-ui-no-sites = No known sites. Find some with a scanner array.
exodrone-ui-distance = distance { $distance }
exodrone-ui-here = Current site
exodrone-ui-explore = Explore
exodrone-ui-known = Go back to:
exodrone-ui-time-left = Time left: { $time }
exodrone-ui-band-plasma = Plasma absorption band: { $value }
exodrone-ui-band-life = Hydrocarbons and molecular oxygen: { $value }
exodrone-ui-band-technology = Narrow-band radio waves: { $value }
exodrone-ui-band-radiation = Exotic radiation: { $value }
exodrone-ui-band-density = Increased density: { $value }
exodrone-ui-band-none = No unusual readings.

## Scanner console

exoscanner-ui-title = Scanner array control
exoscanner-ui-failed = SCAN FAILED!
exoscanner-ui-failed-description = The power of the dishes fell during the scan.
exoscanner-ui-scanning = Scan in progress
exoscanner-ui-power = Dish power: { $power }
exoscanner-ui-stop = STOP SCAN
exoscanner-ui-wide = Wide scan
exoscanner-ui-wide-description = Finds new sites. Every next scan reaches farther and takes longer.
exoscanner-ui-wide-done = Everything in range has already been found.
exoscanner-ui-scan = Scan ({ $time })
exoscanner-ui-scan-impossible = No dish can scan this
exoscanner-ui-scan-done = Done
exoscanner-ui-no-power = No working dishes.
exoscanner-ui-sites = Known sites
exoscanner-ui-no-sites = No known sites. Start with a wide scan.
exoscanner-ui-select = Select a site from the list.
exoscanner-ui-site-power = Dish power for this site: { $power }
exoscanner-ui-conditions = Special scan conditions
exoscanner-ui-bands = Spectrographic data
exoscanner-ui-point = Point scan
exoscanner-ui-point-description = Shows what the site is and its spectrographic data.
exoscanner-ui-deep = Deep scan
exoscanner-ui-deep-description = Shows signs of what can be found on the site.

exoscanner-scan-wide = Wide scan
exoscanner-scan-point = Point scan: { $site }
exoscanner-scan-deep = Deep scan: { $site }

exoscanner-condition-nebula = Nebula: the site is within an unusually dense nebula. To reduce scanner noise, place the dishes at least 15 tiles apart.
exoscanner-condition-pulsar = Pulsar: a pulsar near the site requires dishes to be shielded from electromagnetic noise. Make sure no other machines are working within 2 tiles of the dish.
exoscanner-condition-asteroid-belt = Asteroid belt: it obscures the line of sight from the station to the site. Place the dishes off the station.
exoscanner-condition-black-hole = Black hole: a black hole in the background requires a precise focus. Surround every dish with at least 7 walls.
exoscanner-condition-easy = Easy scan: the power of all dishes is doubled.

## Command

cmd-exodroneadventure-desc = Creates a site with a chosen drone adventure next to the station.
cmd-exodroneadventure-help = Usage: exodroneadventure <adventure>
cmd-exodroneadventure-hint = <adventure>
cmd-exodroneadventure-success = Created a site: { $site }.
