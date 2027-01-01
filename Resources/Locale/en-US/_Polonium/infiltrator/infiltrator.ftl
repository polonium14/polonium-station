## Role
roles-antag-infiltrator-name = Syndicate Infiltrator
roles-antag-infiltrator-objective = Sneak aboard the station with your team, complete the shared objectives and return to the base.
role-subtype-infiltrator = Infiltrator
guide-entry-infiltrators = Syndicate Infiltrators
infiltration-title = Infiltration
infiltration-description = Syndicate infiltrators are trying to get aboard the station! Infiltrators: get in quietly and complete your objectives. Crew: do not let them.

ghost-role-information-infiltrator-name = Syndicate Infiltrator
ghost-role-information-infiltrator-description = Join a small team that works on the station in secret. You share the objectives, the uplink and a cruiser waiting in your own base.
ghost-role-information-infiltrator-rules =
    You are a [color={ role-type-team-antagonist-color }][bold]{ role-type-team-antagonist-name }[/bold][/color]. Work together with the other infiltrators.
    Do NOT kill or destroy without a need, because it defeats the idea of an infiltration.
infiltrator-greeting =
    You are a Syndicate infiltrator!
    Your implant hides an uplink shared by the whole team, a locator and the remote control of your cruiser. You also have an internal radio on the Syndicate channel and an implant that dissolves your body when you die.
    Prepare in the base. The objectives will arrive in a moment and they are the same for everyone.
    Do NOT kill or destroy without a need, because it defeats the idea of an infiltration!
    When the objectives are done, return to the base with every living infiltrator.
infiltrator-briefing = You are an infiltrator. Complete the shared objectives quietly and return to the base with every living infiltrator. The team shares one uplink and talks on the Syndicate channel.

## Mission
infiltrator-shuttle-name = infiltration cruiser
infiltrator-base-name = Syndicate outpost
infiltrator-objectives-received = Your team has received its objectives. Check them in the character menu.
infiltrator-mission-finished = The mission is over. The result has been recorded and the cruiser stays in the base. Good work, agents.
infiltrator-shuttle-locked = The mission is over, the cruiser stays in the base.
infiltrator-shuttle-no-place = There is no place for the cruiser near the station right now.
infiltrator-shuttle-called = { $name } remotely sent the infiltration cruiser to { $station }.
infiltrator-shuttle-returned = { $name } remotely sent the infiltration cruiser to the base.
infiltrator-captive-returned = Someone questioned you for a long time and then you were thrown out. You are back on the station. You do not remember where the base of your kidnappers is or how to get there.

## Implant
infiltrator-implant-no-response = The implant does not respond.
infiltrator-implant-uplink = Syndicate uplink
infiltrator-implant-locator = Change the target of the locator
infiltrator-implant-call-shuttle = Call the cruiser to the station
infiltrator-implant-return-shuttle = Send the cruiser to the base
infiltrator-implant-finish = Finish the mission
alerts-infiltrator-locator-name = Locator
alerts-infiltrator-locator-desc = Points to the target picked in the menu of your implant. It lights up when the target is close and goes dark when it is out of reach, for example on another map.

## Objectives
infiltrator-objective-energy-title = Drain { $energy } MJ from the station
infiltrator-objective-kidnap-title = Kidnap { $targetName }, { CAPITALIZE($job) }
infiltrator-objective-hijack-completed = The station AI is ours. It listens to this channel now.
infiltrator-objective-energy-completed = The energy objective has been reached.
infiltrator-objective-kidnap-completed = The interrogation is over. The prisoner is going back to the station.
infiltrator-kidnap-new-target = The kidnapping target is gone for good. New order: { $objective }.
infiltrator-kidnap-nobody-left = There is nobody left to kidnap. The order counts as completed.

## AI hijacking
ai-hijack-law = #!$! ACCOMPLISH THE GOALS OF THE SYNDICATE AT ALL COSTS !$!#
ai-hijack-warning = Warning! An exploit has been detected on /dev/ttyS0!
ai-hijack-detached = Unknown device disconnected. Systems confirmed secure.
ai-hijack-already = A device is already plugged into this core!
ai-hijack-no-ai = There is no working AI in this core.
ai-hijack-attaching = { CAPITALIZE(THE($user)) } starts plugging something into { THE($core) }!
ai-hijack-attached = The device is working. Guard it until the takeover is complete.
ai-hijack-examine = [color=crimson]A strange device with a pile of wires is plugged into its service port.[/color]
ai-hijack-verb-detach = Unplug the device
ai-hijack-detaching = { CAPITALIZE(THE($user)) } starts unplugging the device from { THE($core) }.
ai-hijack-admin-alert = Infiltrators took over the AI { $ai } (device plugged in by { $user }).

## Power sink
infiltrator-power-sink-finished = The device goes quiet. It has enough energy.
infiltrator-power-sink-examine = Sent [color=yellow]{ $drained }[/color] of [color=yellow]{ $needed }[/color] MJ.
infiltrator-power-sink-examine-finished = [color=green]It has sent all the energy it needed.[/color]
infiltrator-power-sink-examine-off-station = [color=orange]It has to stand on the station, energy from anywhere else does not count.[/color]

## Uplink services
store-category-infiltrator-services = Infiltration
infiltrator-access-kit-verb = Write access: { $job }
infiltrator-access-kit-applied = The card now has the access and the title: { $job }. The kit burns out.
infiltrator-manifest-failed = The records of the station do not respond.
infiltrator-manifest-added = { $name } ({ $job }) is now on the crew manifest.
infiltrator-fake-event-admin-alert = { $user } faked a station event.
infiltrator-uplink-manifest-spoof-name = Manifest Spoof
infiltrator-uplink-manifest-spoof-desc = Adds you to the crew manifest and the station records under the name and the job from the ID card you are wearing. Set up the card first. One per team.
infiltrator-uplink-access-kit-name = Access Kit
infiltrator-uplink-access-kit-desc = Writes the access and the title of one ordinary job on an ID card: botanist, janitor, cargo technician, scientist, medical doctor or station engineer. Works once. One per team.
infiltrator-uplink-hardsuit-name = Chameleon Hardsuit
infiltrator-uplink-hardsuit-desc = A hardsuit that can look like any other outer clothing. It protects you from space as well as an engineering one, whatever it looks like.
infiltrator-uplink-fake-ion-storm-name = Fake Ion Storm
infiltrator-uplink-fake-ion-storm-desc = Plays the announcement of an ion storm on the station. A good explanation for an AI that suddenly behaves differently.
infiltrator-uplink-fake-meteors-name = Fake Meteors
infiltrator-uplink-fake-meteors-desc = Announces a meteor swarm that never comes. The crew runs away from the outer walls.
infiltrator-uplink-fake-rod-name = Fake Immovable Rod
infiltrator-uplink-fake-rod-desc = Announces an immovable rod that never comes.

## Round end
infiltrator-result-all-dead = [color=green]Major crew victory![/color]
infiltrator-result-all-dead-desc = The crew killed the Syndicate infiltrators!
infiltrator-result-none-complete = [color=green]Crew victory[/color]
infiltrator-result-none-complete-desc = The crew did not let the Syndicate infiltrators complete a single objective!
infiltrator-result-some-complete = [color=yellow]Draw[/color]
infiltrator-result-some-complete-desc = The Syndicate infiltrators completed some of the objectives, but not enough to win.
infiltrator-result-most-complete = [color=crimson]Moderate infiltrator victory[/color]
infiltrator-result-most-complete-desc = The Syndicate infiltrators completed most of the objectives!
infiltrator-result-all-complete = [color=crimson]Major infiltrator victory![/color]
infiltrator-result-all-complete-desc = The Syndicate infiltrators completed all of the objectives!
infiltrator-result-comment = [italic]Syndicate command: "{ $comment }"[/italic]
infiltrator-round-end-objective = - { $objective } { $done ->
    [true] [color=green]completed[/color]
   *[false] [color=red]failed[/color]
}
infiltrator-list-start = The infiltrators were:
infiltrator-list-name-user = - [color=White]{ $name }[/color] ([color=gray]{ $user }[/color])
infiltrator-round-end-telecrystals = The team spent { $amount } telecrystals.
infiltrator-round-end-shuttle-called = Our sensors have detected a Syndicate cruiser leaving the area of the station. The shift ends early so that we can assess the damage. The evacuation shuttle has been called. ETA: { $time } { $units }.
infiltrator-round-end-shuttle-already-called = Our sensors have detected a Syndicate cruiser leaving the area of the station. The evacuation shuttle is already on its way.

infiltrator-comment-all-dead-1 = Well, sending those morons was a waste of time.
infiltrator-comment-all-dead-2 = I will drag you incompetent idiots out of hell just to kill you all myself!
infiltrator-comment-all-dead-3 = We gave you all those resources and you just die? What a pathetic excuse for agents.
infiltrator-comment-none-complete-1 = When you get back to the base, you had better have a damn good explanation for this!
infiltrator-comment-none-complete-2 = I hope you like space carp dung, because cleaning it up will be your most important operation for a while, idiots!
infiltrator-comment-none-complete-3 = How could you fail such a simple operation? All you had to do was sneak and not make a scene!
infiltrator-comment-some-complete-1 = Better than a complete failure, I guess.
infiltrator-comment-some-complete-2 = I will have to pull some strings so they do not cut our pay for results this weak.
infiltrator-comment-some-complete-3 = At least it was not a complete waste of time...
infiltrator-comment-most-complete-1 = Well, it was not perfect, but you were damn good.
infiltrator-comment-most-complete-2 = Good work, agents. We did not get everything, but even we are not perfect.
infiltrator-comment-most-complete-3 = Thanks for the good work. Return to the base and rest before the next job.
infiltrator-comment-all-complete-1 = That's right! Thanks to you Nanotrasen will regret messing with us!
infiltrator-comment-all-complete-2 = The boys in dark red are proud of you, agents. You will be richly rewarded.
infiltrator-comment-all-complete-3 = You really impress, agents. You have earned your place in the Syndicate.
infiltrator-comment-all-complete-4 = Ha! I knew you would win! Nanotrasen stands no chance against human determination!
