roles-antag-pulse-demon-name = Pulse Demon
roles-antag-pulse-demon-objective = Live in the cables, hijack APCs and drain the station's power.
role-subtype-pulse-demon = Pulse Demon
pulse-demon-round-end-agent-name = pulse demon
objective-issuer-pulse-demon = [color=#ffd65c]Hunger for power[/color]

ghost-role-information-pulse-demon-name = Pulse Demon
ghost-role-information-pulse-demon-description = You are a living surge of electricity. Move through the power cables, hijack APCs and turn the station's own machines against it.
ghost-role-information-pulse-demon-rules =
    You are a minor antagonist. Hijack APCs, drain power and survive.
    You can kill those who stand in your way, but don't try to wipe out the crew or tear the station apart.
pulse-demon-briefing = You live in the power cables and you die without them. Stop in an APC to hijack it. For each hijacked APC you get new abilities, and from inside of it you control the machines it powers, just like a station AI. Under a floor, in a wall or in a machine nobody sees you and only an EMP can hurt you. Where the cables are uncovered, people can see you and hit you.

## Objectives
objective-condition-pulse-demon-hijack-title = Hijack { $count } APCs
objective-condition-pulse-demon-hijack-description = Every APC you have ever hijacked counts, even if someone takes it apart later.
objective-condition-pulse-demon-drain-title = Drain { $count } MJ of energy
objective-condition-pulse-demon-drain-description = Only energy from batteries counts: APCs, substations and SMES units. The big ones give ten times more.

## Life
pulse-demon-admin-no-cable = The pulse demon did not appear: no cable on the station has power.
pulse-demon-emp = The pulse tears you apart!
pulse-demon-death = The demon bursts into sparks with a wail!
pulse-demon-crackle = Something crackles in the cables...
alerts-pulse-demon-charge-name = Charge
alerts-pulse-demon-charge-desc = Your energy in kilojoules. You pay with it for abilities. Every hijacked APC lets you hold more.
alerts-pulse-demon-no-power-name = No Power
alerts-pulse-demon-no-power-desc = There is nothing to feed on here. You are losing health!
alerts-pulse-demon-no-regen-name = Disrupted
alerts-pulse-demon-no-regen-desc = An electromagnetic pulse hit you. For now you don't heal.

## Hijacking
pulse-demon-hijack-start = You are hijacking the APC. Don't move...
pulse-demon-hijack-done = The APC is yours! Hijacked so far: { $count }.
pulse-demon-hijack-failed = You can't hijack that now.
pulse-demon-apc-lost = You have lost one of your APCs!
pulse-demon-apc-examine = [color=#ffd65c]It buzzes unevenly, and sparks run over its screen. Something has taken control of it. Taking it apart should help.[/color]
pulse-demon-verb-bolt = Bolt
pulse-demon-verb-unbolt = Unbolt
pulse-demon-verb-electrify = Electrify
pulse-demon-verb-unelectrify = Stop electrifying
pulse-demon-verb-emergency-on = Turn on emergency access
pulse-demon-verb-emergency-off = Turn off emergency access

## Abilities
pulse-demon-needs-charge = You need { $amount } kJ.
pulse-demon-needs-apc = You have to be in an APC you have hijacked.
pulse-demon-not-powered-by-apc = The hijacked APC you are in doesn't power that.
pulse-demon-no-cameras = This APC powers no cameras.
pulse-demon-drain-on = You drain the batteries you are in.
pulse-demon-drain-off = You leave the batteries alone.
pulse-demon-sustain-on = You can leave the cables now.
pulse-demon-sustain-off = You stay in the cables.
pulse-demon-sustain-needs-cable = Go back to a cable first, otherwise you would die!
pulse-demon-shocks-on = Your shocks go through insulation.
pulse-demon-shocks-off = Insulation stops your shocks again.
pulse-demon-hop-no-cable = There is no cable there.
pulse-demon-emag-failed = Nothing in it can be unlocked.
pulse-demon-emp-too-far = That is too far away.
pulse-demon-drain-no-source = There is nothing to drain there.
pulse-demon-drained = Drained: { $amount } kJ.
pulse-demon-overload-failed = That can't be overloaded.
pulse-demon-overload-warning = { CAPITALIZE(THE($machine)) } hums louder and louder!
pulse-demon-overload-stopped = { CAPITALIZE(THE($machine)) } goes quiet.

## Whisper
pulse-demon-whisper-no-mind = There is nobody there to talk to.
pulse-demon-whisper-title = Demonic Whisper
pulse-demon-whisper-prompt = Message to { THE($target) }
pulse-demon-whisper-heard = [color=#ffd65c][italic]A strange, crackling voice sounds in your head:[/italic] { $message }[/color]
pulse-demon-whisper-own = [color=#ffd65c][italic]You whisper to { $name }:[/italic] { $message }[/color]
pulse-demon-whisper-ghosts = [color=#ffd65c][italic]The pulse demon whispers to { $name }:[/italic] { $message }[/color]

## Store
store-currency-display-pulse-demon-apc = APC
store-category-pulse-demon-abilities = Abilities
store-category-pulse-demon-ability-upgrades = Ability Upgrades
store-category-pulse-demon-body = Body
store-pulse-demon-cable-hop-name = Cable Hop
store-pulse-demon-cable-hop-desc = Leap to another cable up to 15 tiles away for 200 kJ. The spark shocks whoever stands in its way.
store-pulse-demon-emag-name = Electromagnetic Tampering
store-pulse-demon-emag-desc = Unlock the hidden functions of machines powered by a hijacked APC. Costs 200 kJ.
store-pulse-demon-emp-name = Electromagnetic Pulse
store-pulse-demon-emp-desc = Make an EMP where you click for 300 kJ. Be careful not to hit yourself!
store-pulse-demon-overload-name = Overload Machine
store-pulse-demon-overload-desc = Blow up a machine powered by a hijacked APC for 500 kJ. Fully upgraded, it breaks through the hull.
store-pulse-demon-remote-hijack-name = Remote Hijack
store-pulse-demon-remote-hijack-desc = Hijack an APC from up to 10 tiles away for 200 kJ.
store-pulse-demon-remote-drain-name = Remote Drain
store-pulse-demon-remote-drain-desc = Take a lot of energy at once from a source up to 10 tiles away. Costs 50 kJ.
store-pulse-demon-strong-shocks-name = Strong Shocks
store-pulse-demon-strong-shocks-desc = Your shocks can go through insulated gloves, for 200 kJ each.
store-pulse-demon-cable-hop-upgrade-name = Faster Cable Hop
store-pulse-demon-cable-hop-upgrade-desc = You can use Cable Hop more often: the wait gets a third shorter.
store-pulse-demon-emag-upgrade-name = Faster Tampering
store-pulse-demon-emag-upgrade-desc = You can use Electromagnetic Tampering more often: the wait gets a third shorter.
store-pulse-demon-emp-upgrade-name = Faster Pulse
store-pulse-demon-emp-upgrade-desc = You can use Electromagnetic Pulse more often: the wait gets a third shorter.
store-pulse-demon-overload-upgrade-name = Faster Overload
store-pulse-demon-overload-upgrade-desc = You can use Overload Machine more often: the wait gets a third shorter. The fourth upgrade makes the explosion break through the hull.
store-pulse-demon-remote-drain-upgrade-name = Faster Remote Drain
store-pulse-demon-remote-drain-upgrade-desc = You can use Remote Drain more often: the wait gets a third shorter.
store-pulse-demon-hijack-speed-name = Speed
store-pulse-demon-hijack-speed-desc = You hijack APCs 3 seconds faster, but it always takes at least 6.
store-pulse-demon-drain-name = Absorption
store-pulse-demon-drain-desc = You drain batteries faster: 5 kW more from an APC, and ten times that from substations and SMES units.
store-pulse-demon-max-health-name = Toughness
store-pulse-demon-max-health-desc = You have half as much health again.
store-pulse-demon-regeneration-name = Regeneration
store-pulse-demon-regeneration-desc = You heal 1 more health every second while you have power.
store-pulse-demon-endurance-name = Endurance
store-pulse-demon-endurance-desc = You lose less health without power and outside of cables. After five upgrades you lose none.
store-pulse-demon-cable-charge-name = Efficiency
store-pulse-demon-cable-charge-desc = Powered cables charge you too, with 1 kW more for each upgrade.
store-pulse-demon-capacity-name = Capacity
store-pulse-demon-capacity-desc = You can hold 100 kJ more.
store-pulse-demon-off-cable-speed-name = Crawling
store-pulse-demon-off-cable-speed-desc = You move faster outside of cables.
