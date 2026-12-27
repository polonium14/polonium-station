slime-breed-grey = grey
slime-breed-orange = orange
slime-breed-purple = purple
slime-breed-blue = blue
slime-breed-metal = metal
slime-breed-yellow = yellow
slime-breed-dark-purple = dark purple
slime-breed-dark-blue = dark blue
slime-breed-silver = silver
slime-breed-red = red
slime-breed-green = green
slime-breed-pink = pink
slime-breed-gold = gold
slime-breed-bluespace = bluespace
slime-breed-sepia = sepia
slime-breed-cerulean = cerulean
slime-breed-pyrite = pyrite
slime-breed-oil = oil
slime-breed-light-pink = light pink
slime-breed-black = black
slime-breed-adamantine = adamantine
slime-breed-rainbow = rainbow
slime-breed-dark-green = dark green
slime-breed-cobalt = cobalt
slime-breed-dark-grey = dark grey
slime-breed-crimson = crimson

xeno-slime-name-baby = baby { $breed } slime
xeno-slime-name-adult = { $breed } slime
xeno-slime-name-old = old { $breed } slime
xeno-slime-name-elder = elder { $breed } slime
xeno-slime-examine-tamer = [color=green]It wobbles happily at the sight of you.[/color]
xeno-slime-examine-friend = [color=green]It does not seem to mind you.[/color]
xeno-slime-tame-taken = It already trusts someone else.
xeno-slime-tame-success = The slime trusts you now.
xeno-slime-latch-invalid = You can't feed on that.
xeno-slime-latch-attempt = { CAPITALIZE(THE($slime)) } is wrapping itself around { THE($target) }!
xeno-slime-latch-success = { CAPITALIZE(THE($slime)) } wraps itself around { THE($target) } and starts feeding!
xeno-slime-torn-off = { CAPITALIZE(THE($slime)) } is torn off { THE($victim) }!
xeno-slime-toxin-yawn = You yawn.

xeno-slime-say-greet = Hello... friend...
xeno-slime-say-follow = I follow...
xeno-slime-say-stop = I stop...
xeno-slime-say-refuse = No...
xeno-slime-say-attack = I eat it...
xeno-slime-say-attack-whom = Whom...?
xeno-slime-say-attack-friend = No... friend...

slime-extract-reaction = The extract starts to bubble!
slime-extract-no-room = There are too many slimes already. The extract does not react.
slime-extract-examine = { $uses ->
    [0] It has nothing left to give.
    [one] It can react [color=yellow]once[/color].
    *[other] It can react [color=yellow]{ $uses }[/color] times.
}

slime-grinder-refuses = This will not go into the grinder.
monkey-recycler-refuses = Only dead monkeys go in here.

xeno-vac-slot-nozzle = Nozzle
xeno-vac-examine = Slimes in the tank: [color=yellow]{ $count }/{ $max }[/color].
xeno-vac-invalid = The nozzle can't take that in.
xeno-vac-full = The tank is full.
xeno-vac-empty = The tank is empty.
xeno-vac-no-tank = You need a xenovac tank on your back.

xenobiology-console-no-access = Access denied.
xenobiology-console-in-use = Someone is already using the console.
xenobiology-cubes-full = There is no room for more monkey cubes.
xenobiology-console-potions-full = There is no room for more potions.
xenobiology-cubes-stored = { $count ->
    [one] You load a monkey cube.
    *[other] You load { $count } monkey cubes.
}
xenobiology-console-examine = Inside: slimes [color=yellow]{ $slimes }[/color], monkey cubes [color=yellow]{ $cubes }[/color], potions [color=yellow]{ $potions }[/color].
xenobiology-console-no-slime = There is no slime here.
xenobiology-console-slimes-full = There is no room for more slimes.
xenobiology-console-slimes-empty = There are no slimes stored.
xenobiology-console-blocked = Something is in the way.
xenobiology-console-cubes-empty = There are no monkey cubes left.
xenobiology-console-no-recycler = There is no working monkey recycler nearby.
xenobiology-console-no-monkey = There is no dead monkey here.
xenobiology-console-potions-empty = There are no potions left.
xenobiology-console-scan = { $name }: breed { $breed }, hunger { NATURALFIXED($hunger, 0) }/{ NATURALFIXED($goal, 0) }, mutation { $mutation }%, extracts { $extracts }. Slimes on the station: { $population }/{ $max }.
xenobiology-console-status-slimes = Slimes: { $count }/{ $max }
xenobiology-console-status-cubes = Monkey cubes: { $count }
xenobiology-console-status-potions = Potions: { $count }

slime-scanner-title = Slime Scanner
slime-scanner-empty = Scan a slime or an extract
slime-scanner-breed = Breed: [color=yellow]{ $breed }[/color]
slime-scanner-hunger-baby = Food eaten: [color=yellow]{ NATURALFIXED($hunger, 0) }[/color], grows up at { NATURALFIXED($goal, 0) }
slime-scanner-hunger-adult = Food eaten: [color=yellow]{ NATURALFIXED($hunger, 0) }[/color], splits at { NATURALFIXED($goal, 0) }
slime-scanner-mutation = Mutation chance: [color=yellow]{ $chance }%[/color]
slime-scanner-mutations = Can mutate into: { $breeds }
slime-scanner-extracts = Extracts from the grinder: [color=yellow]{ $count }[/color]
slime-scanner-special = All the offspring will be: [color=yellow]{ $breed }[/color]
slime-scanner-population = Slimes on the station: [color=yellow]{ $count }/{ $max }[/color]
slime-scanner-uses = Reactions left: [color=yellow]{ $count }[/color]

slime-reaction-reagent = { $reagent } { $amount }u
slime-reaction-line = [color=yellow]{ $reagents }[/color]: { $effect }
slime-guide-mutations = Mutates into: { $breeds }.
slime-guide-no-mutations = Does not mutate any further.
slime-guide-special = Born from a { $breed } slime: { $hint }.

slime-potion-invalid = The potion does not work on this.
slime-potion-no-effect = The potion would change nothing.
slime-potion-already-coated = This has already been covered with the same potion.
slime-potion-dead = It is too late for potions.
slime-potion-has-mind = There is already a mind in there.
slime-potion-asked = You wait for an answer...
slime-potion-name-title = New name
slime-potion-name-prompt = Name
slime-potion-name-invalid = This name is no good.
slime-potion-name-consent = { $user } wants to pour a potion over you that will change your name to "{ $name }". Do you agree?
slime-potion-sex-consent = { $user } wants to pour a potion over you that will change your sex. Do you agree?
slime-potion-consent-title = Strange Potion
slime-potion-consent-accept = Agree
slime-potion-consent-refuse = Refuse

slime-potion-steroid-applied = The slime swells. It will leave more extracts behind.
slime-potion-stabilizer-applied = The slime calms down. Its offspring will mutate less often.
slime-potion-mutation-applied = The slime ripples. Its offspring will mutate more often.
slime-potion-docility-applied = The slime becomes as gentle as a lamb.
slime-potion-enhancer-applied = The extract comes back to life.
slime-potion-fireproof-applied = A film that fire can't touch covers { THE($target) }.
slime-potion-speed-applied = { CAPITALIZE(THE($target)) } will no longer slow anyone down.
slime-potion-mech-applied = The joints of { THE($target) } move with ease.
slime-potion-radio-applied = Voices from the radio reach { THE($target) }.
slime-potion-sentience-applied = Something stirs in the eyes of { THE($target) }.
slime-potion-name-applied = From now on this is { THE($target) }.
slime-potion-sex-applied = The body of { THE($target) } changes.
slime-potion-mind-applied = You look at the world through the eyes of { THE($target) }.

slime-reaction-grey-water = makes epinephrine in the extract
slime-reaction-grey-plasma = spawns three baby grey slimes
slime-reaction-grey-blood = makes three monkey cubes
slime-reaction-orange-water = lets out a cloud of tear gas
slime-reaction-orange-plasma = blinds and sets fire to everyone nearby after 3 seconds
slime-reaction-orange-blood = makes capsaicin oil in the extract
slime-reaction-purple-water = makes an artifact fragment
slime-reaction-purple-plasma = makes slime steroid
slime-reaction-purple-blood = makes regenerative jelly in the extract
slime-reaction-blue-water = lets out slippery foam
slime-reaction-blue-plasma = makes frost oil in the extract
slime-reaction-blue-blood = makes slime stabilizer
slime-reaction-metal-water = makes glass and reinforced glass
slime-reaction-metal-plasma = makes steel and plasteel
slime-reaction-metal-blood = makes a random meal and drink
slime-reaction-yellow-water = makes a core that keeps glowing
slime-reaction-yellow-plasma = makes a power cell that charges itself
slime-reaction-yellow-blood = lets out an electromagnetic pulse after 3 seconds
slime-reaction-dark-purple-water = makes 30 sheets of plastic
slime-reaction-dark-purple-plasma = makes 3 sheets of plasma
slime-reaction-dark-blue-water = makes a fireproofing potion
slime-reaction-dark-blue-plasma = chills everyone nearby and puts out their flames after 3 seconds
slime-reaction-dark-blue-blood = makes leporazine in the extract
slime-reaction-silver-water = lets out metal foam that seals breaches
slime-reaction-silver-plasma = makes 2 silver bars
slime-reaction-silver-blood = makes three goo balls
slime-reaction-bluespace-water = makes 30 bluespace tiles and a bluespace radio potion
slime-reaction-bluespace-plasma = makes a bluespace beaker
slime-reaction-bluespace-blood = teleports everyone nearby after 3 seconds
slime-reaction-sepia-water = makes creatures nearby attack everything for 30 seconds
slime-reaction-sepia-plasma = paralyses everyone nearby after 3 seconds
slime-reaction-sepia-blood = makes 30 sepia tiles
slime-reaction-cerulean-plasma = makes an extract enhancer
slime-reaction-cerulean-blood = lets out foam that cleans the floor
slime-reaction-pyrite-water = hides everyone nearby for a minute
slime-reaction-pyrite-plasma = makes a spray painter with ammo
slime-reaction-pyrite-blood = makes crayons
slime-reaction-red-water = makes a lightening potion
slime-reaction-red-plasma = makes slime mutator
slime-reaction-red-blood = makes mech oil
slime-reaction-green-plasma = makes a toxin in the extract that turns people into slime people for 10 minutes
slime-reaction-green-blood = makes a toxin in the extract that turns people into humans for 10 minutes
slime-reaction-green-radium = makes a toxin in the extract that turns people into a random species for 10 minutes
slime-reaction-pink-water = makes plants nearby mutate
slime-reaction-pink-plasma = makes a docility potion
slime-reaction-pink-blood = makes a gender change potion
slime-reaction-pink-radium = heals everyone nearby after 2 seconds
slime-reaction-gold-water = spawns three gentle animals
slime-reaction-gold-blood = spawns three animals that mind their own business
slime-reaction-gold-plasma = spawns three dangerous creatures after 5 seconds
slime-reaction-oil-water = makes space lube in the extract
slime-reaction-oil-plasma = explodes after 5 seconds
slime-reaction-oil-blood = makes corn oil in the extract
slime-reaction-light-pink-water = lets out calming foam and makes a renaming potion
slime-reaction-light-pink-plasma = makes cognizine in the extract and a sentience potion
slime-reaction-black-water = makes a jelly in the extract that protects from the vacuum
slime-reaction-black-plasma = makes a toxin in the extract that turns people into slimes for 3 minutes
slime-reaction-black-blood = makes a high capacity power cell
slime-reaction-adamantine-water = makes 10 sheets of plasteel
slime-reaction-adamantine-plasma = makes a valuable adamantine bar
slime-reaction-rainbow-plasma = makes a random extract
slime-reaction-rainbow-radium = spawns a random slime
slime-reaction-rainbow-blood = makes a mind transference potion
slime-reaction-dark-green-water = makes Robust Harvest fertilizer in the extract
slime-reaction-dark-green-omnizine = makes a random packet of seeds
slime-reaction-cobalt-plasma = throws everything nearby away after 3 seconds
slime-reaction-cobalt-blood = pulls everything nearby in after 3 seconds
slime-reaction-dark-grey-plasma = makes three random chunks of ore
slime-reaction-dark-grey-blood = summons hostile hivelord brood after 5 seconds
slime-reaction-crimson-plasma = makes doxarubixadone in the extract
slime-reaction-crimson-sulfur = makes a random special shotgun shell

reagent-name-xeno-slime-toxin = slime toxin
reagent-desc-xeno-slime-toxin = Slimes inject it into their prey. It stops the bleeding and makes the prey drowsy.
reagent-name-xeno-regenerative-jelly = regenerative jelly
reagent-desc-xeno-regenerative-jelly = Slowly closes all kinds of wounds.
reagent-name-xeno-black-jelly = black slime jelly
reagent-desc-xeno-black-jelly = Makes the body ignore changes in pressure.
reagent-name-xeno-slime-jelly = slime mutation toxin
reagent-desc-xeno-slime-jelly = Ten units turn a person into a slime person for a while.
reagent-name-xeno-human-toxin = human mutation toxin
reagent-desc-xeno-human-toxin = Ten units turn a person into a human for a while.
reagent-name-xeno-unstable-toxin = unstable mutation toxin
reagent-desc-xeno-unstable-toxin = Ten units turn a person into a member of a random species for a while.
reagent-name-xeno-advanced-toxin = advanced mutation toxin
reagent-desc-xeno-advanced-toxin = Ten units turn a person into a slime for a while.

stack-xeno-bluespace-tile = bluespace tile
stack-xeno-sepia-tile = sepia tile
tiles-xeno-bluespace = bluespace floor
tiles-xeno-sepia = sepia floor
research-technology-xenobiology = Xenobiology
guide-entry-xenobiology = Xenobiology
guide-entry-xenobiology-extracts = Slime Extracts

xeno-slime-grows-older = { CAPITALIZE(THE($slime)) } grows larger instead of splitting.
xeno-slime-elder-changes = { CAPITALIZE(THE($slime)) } is starting to look like a person...
xeno-slime-becomes-person = { CAPITALIZE(THE($slime)) } stands up!
xeno-slime-person-greeting = You have arms, legs and a mind of your own now.
ghost-role-information-xeno-slime-person-name = Slime person from the pens
ghost-role-information-xeno-slime-person-description = An elder slime has matured enough to become a slime person. You start in the pens of the xenobiologists.
ghost-role-information-xeno-slime-person-rules = You are [color=green][bold]neutral[/bold][/color]. You remember nothing from before the change, and the station is completely new to you.

slime-special-hint-dark-green = let it start feeding on grass
slime-special-hint-cobalt = keep it within three tiles of a working gravity generator or a gravitational anomaly
slime-special-hint-dark-grey = give it the remains of a hivelord
slime-special-hint-crimson = burn it badly within two seconds, but do not kill it
slime-special-popup-dark-green = { CAPITALIZE(THE($slime)) } soaks up the juice of the grass.
slime-special-popup-cobalt = { CAPITALIZE(THE($slime)) } bends under the gravity.
slime-special-popup-dark-grey = { CAPITALIZE(THE($slime)) } absorbs the remains.
slime-special-popup-crimson = { CAPITALIZE(THE($slime)) } is tempered by the fire.

slime-feeder-examine-cubes = Monkey cubes: [color=yellow]{ $count }/{ $max }[/color].
slime-feeder-examine-maintain = It keeps slimes fed, but not enough for them to split.
slime-feeder-examine-breed = It feeds slimes until they split, as long as there are fewer than { $limit } nearby.
slime-feeder-verb-maintain = Only maintain
slime-feeder-verb-breed = Breed
slime-feeder-mode-maintain = The feeder will only maintain the slimes.
slime-feeder-mode-breed = The feeder will breed the slimes.
slime-feeder-fed = { CAPITALIZE(THE($slime)) } slurps up some feed.

slime-extract-vendor-title = Slime Extract Vendor
slime-extract-vendor-empty = The machine is empty.
slime-extract-vendor-offer = { $extract } (x{ NATURALFIXED($count, 0) })
slime-extract-vendor-buy = Buy for { NATURALFIXED($price, 0) } cr
slime-extract-vendor-set-price = Set Price
slime-extract-vendor-take = Take Out
slime-extract-vendor-no-access = Only the science department can stock this.
slime-extract-vendor-full = The machine is full.
slime-extract-vendor-stocked = { $count ->
    [one] You put in { $count } extract.
    *[other] You put in { $count } extracts.
}
slime-extract-vendor-sold-out = There are none left.
slime-extract-vendor-price-changed = The price has just changed.
slime-extract-vendor-examine = Extracts inside: [color=yellow]{ $count }[/color].
