# Role

roles-antag-spy-name = Spy
roles-antag-spy-objective = Complete bounties from the uplink in your PDA. Scan items, machines and people with it, collect the rewards and work on your objectives.
role-subtype-spy = Spy
objective-issuer-spy = [color=#c9302c]The spy's employer[/color]
guide-entry-spies = Spies
store-category-spy-rewards = Spy rewards

spy-role-greeting =
    You are a spy!
    An unknown employer pays with equipment for things from the station. The bounty list has items, machines, documents and even parts of people.
    Walk up to a target and scan it with your PDA. The target will vanish and a reward will be waiting in the PDA.
    Other spies see the same list. Whoever scans the target first gets the reward.
spy-role-greeting-uplink = The uplink is in your PDA, on the settings tab.
spy-role-greeting-no-uplink = You have no PDA on you. Get any and pick "Turn into a spy uplink" from its right-click menu.
spy-role-briefing = Your bounties are in your PDA, in the settings. Scan a target with that PDA to take it and get the reward. If you lose the uplink, you can remake it in any other PDA through its right-click menu.

spy-round-end-agent-name = spy
spy-round-end-claimed =
    { $count ->
        [0] { $name }: no bounties completed.
        [one] { $name }: { $count } bounty completed. Reward: { $rewards }.
       *[other] { $name }: { $count } bounties completed. Rewards: { $rewards }.
    }

admin-verb-text-make-spy = Make Spy
admin-verb-make-spy = Make the target into a Spy.
cmd-spyrefresh-desc = Draws a new list of spy bounties right away.
cmd-spyrefresh-help = Usage: spyrefresh
cmd-spyrefresh-done = Refreshed bounty lists: { $count }.

# Uplink

spy-uplink-pda-button = Spy uplink
spy-uplink-pda-button-description = Bounty list and rewards to collect
spy-uplink-title = Spy uplink
spy-uplink-footer = Leave nothing but an empty space.
spy-uplink-tab-bounties = Bounties
spy-uplink-tab-rewards = Rewards ({ $count })
spy-uplink-refresh-time = New bounties in { $time }
spy-uplink-no-rewards = No rewards are waiting.
spy-uplink-reward = [bold]Reward:[/bold] { $reward }
spy-uplink-collect = Collect
spy-uplink-status-claimed = Completed
spy-uplink-status-blocked = Not for you
spy-uplink-difficulty-easy = Easy
spy-uplink-difficulty-medium = Medium
spy-uplink-difficulty-hard = Hard

spy-uplink-examine = [color=#c9302c]This is your uplink. The bounty list is in the settings of this PDA.[/color]
spy-uplink-verb-scan = Scan with the uplink
spy-uplink-verb-make = Turn into a spy uplink
spy-uplink-made = This PDA is your uplink now.

spy-uplink-scan-done = Bounty completed. Ready to collect: { $reward }.
spy-uplink-scan-wrong-target = This is not on the bounty list: { $target }.
spy-uplink-scan-expired = This bounty is no longer on the list.
spy-uplink-scan-claimed = Someone has already completed this bounty.
spy-uplink-scan-blocked = You cannot take this bounty.
spy-uplink-scan-has-mind = The uplink cannot take someone with a mind of their own.
spy-uplink-scan-not-helpless = This person has to be helpless: unconscious, stunned, asleep or cuffed.
spy-uplink-scan-photo-dead = This person has to be alive in the photograph.
spy-uplink-scan-photo-place = This photograph was taken in the wrong place.
spy-uplink-victim = You feel that something is missing: { $item }!

# Bounties

spy-bounty-item-name = Item: { $item }
spy-bounty-item-desc = Find on the station and scan: { $item }. It does not matter whose it is.
spy-bounty-machine-name = Device: { $machine }
spy-bounty-machine-desc = Scan: { $machine }. Place: { $place }. Any such device from there counts, even if someone moves it.
spy-bounty-belonging-name = { $item }, owner: { $person }
spy-bounty-belonging-desc = Scan the item itself or its helpless owner. { $person }, job: { $job }.
spy-bounty-organ-name = { $organ }, owner: { $person }
spy-bounty-organ-desc = Scan the helpless owner or the severed part itself. { $person }, job: { $job }.
spy-bounty-photo-name = Photograph: { $person }
spy-bounty-photo-desc = Take a photograph of this person while they are alive and scan it. Aim the camera right at them. Job: { $job }. Faxed copies do not count.
spy-bounty-photo-place-desc = Take a photograph of this person while they are alive and scan it. Aim the camera right at them. Job: { $job }. Place: { $place }. Faxed copies do not count.

spy-photo-place-command = the command area (bridge, offices, vault)
spy-photo-place-security = the Security department
spy-photo-place-engineering = the Engineering department
spy-photo-place-medical = the Medical department
spy-photo-place-science = the Research and Development department
spy-photo-place-cargo = the Cargo department
