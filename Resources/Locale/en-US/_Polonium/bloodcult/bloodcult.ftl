## Role
roles-antag-blood-cultist-name = Blood Cultist
roles-antag-blood-cultist-objective = Gather the power of the cult with rituals, convert the crew and summon Nar'Sie.
role-subtype-blood-cultist = Blood Cultist
role-subtype-blood-cult-construct = Blood Cult Construct
role-subtype-purified-construct = Purified Construct
blood-cult-role-greeting =
    You are a servant of Nar'Sie, the Geometer of Blood. Together with other cultists you will summon her to this station.
    Draw runes with your ritual dagger, convert the crew on a rune of offering and finish the rituals listed in your character window. They fill the power of the cult. When it reaches 100%, draw the rune of dimensional rending and invoke it with three cultists.
    You talk to the other cultists with :k.
blood-cult-role-briefing = You serve Nar'Sie. Finish rituals, convert the crew and summon the Geometer of Blood. Cult channel: :k.
blood-cult-role-briefing-construct = You are a servant of the blood cult. Obey the cultists and help them summon Nar'Sie. Cult channel: :k.
blood-cult-role-briefing-purified-construct = You have been cleansed of Nar'Sie's influence. Help the chaplain and the crew stop the blood cult.
objective-issuer-blood-cult = [color=crimson]Nar'Sie[/color]

ghost-role-information-soul-shard-name = Soul Shard
ghost-role-information-soul-shard-description = A soul trapped in a shard, which can become a construct of the blood cult.
ghost-role-information-soul-shard-rules = You are a servant of the blood cult. Obey the cultists and help them summon Nar'Sie.
ghost-role-information-purified-shard-name = Purified Soul Shard
ghost-role-information-purified-shard-description = A cleansed soul in a shard, which can become a construct that helps the crew against the blood cult.

alerts-blood-cult-empowered-name = Empowered
alerts-blood-cult-empowered-desc = You can prepare up to four spells, faster and with less blood. Stay on the rune or on the floor of the cult.

chat-radio-blood-cult = Cult
contraband-examine-text-BloodCult =
    { $type ->
        *[item] [color={$color}]This item belongs to the blood cult and is highly illegal![/color]
        [reagent] [color={$color}]This reagent belongs to the blood cult and is highly illegal![/color]
    }

admin-verb-text-make-bloodcult = Make Blood Cultist
admin-verb-make-bloodcult = Make the target into a blood cultist.
blood-cult-title = Blood Cult
blood-cult-description = Servants of Nar'Sie are hiding among the crew. Find them before they summon their goddess.
guide-entry-blood-cult = Blood Cult

## Messages
blood-cult-message = [color=crimson][bold]{ $message }[/bold][/color]
blood-cult-announcement-sender = Higher Dimensional Affairs
blood-cult-deconverted-others = { $name } looks like they have just returned to their old faith!

## Round end
blood-cult-round-end-agent-name = blood cultist
blood-cult-round-end-win = [color=crimson]The cult has summoned Nar'Sie![/color]
blood-cult-round-end-loss = [color=green]The crew has stopped the blood cult.[/color]
blood-cult-round-end-power = Power of the cult: { $power }%. Crew members sacrificed: { $sacrificed }.
blood-cult-round-end-prisoners = Prisoners of the cult: { $names }.
blood-cult-round-end-name = - [color=white]{ $name }[/color] ([color=gray]{ $username }[/color])

## Character window
blood-cult-status-power = [bold]Power of the cult: { $power }%[/bold]
blood-cult-status-limit = Living cultists: { $count }/{ $limit }
blood-cult-status-souls = Souls for reviving cultists: { $count }
blood-cult-status-prisoners = Prisoners: { $names }
blood-cult-status-personal = [bold]Your rituals[/bold]
blood-cult-status-shared = [bold]Rituals of the whole cult[/bold]
blood-cult-status-ritual = - { $name } ({ $progress }/{ $goal }, +{ $power }%): { $description }

## Power
blood-cult-ritual-done = { $name } finishes the ritual "{ $ritual }".
blood-cult-ritual-done-shared = The cult finishes the ritual "{ $ritual }".
blood-cult-power-gained = { $reason } Power of the cult: { $power }%.
blood-cult-power-eyes = The veil weakens as your cult grows, and your eyes begin to glow...
blood-cult-power-halo = Your cult is ascendant and the red harvest approaches. You can't hide your true nature for much longer!
blood-cult-power-full = The power of the cult is full! Draw the rune of dimensional rending on the station. Three cultists have to invoke it.
blood-cult-admin-power-full = The blood cult has gathered 100% of its power and can now summon Nar'Sie.
blood-cult-admin-narsie = { $name } is summoning Nar'Sie: { $location }.

## Rituals
blood-cult-ritual-animal = Animal offering
blood-cult-ritual-animal-desc = Sacrifice an animal, like a mouse or a monkey, on a rune of offering.
blood-cult-ritual-cameras = Blind the cameras
blood-cult-ritual-cameras-desc = Disable 3 working cameras with the electromagnetic pulse spell.
blood-cult-ritual-confusion = Sow confusion
blood-cult-ritual-confusion-desc = Send hallucinations to 2 different people outside of the cult.
blood-cult-ritual-blood = First blood
blood-cult-ritual-blood-desc = Wound 3 different people outside of the cult with a cult dagger, sword or spear.
blood-cult-ritual-silencing = Silencing
blood-cult-ritual-silencing-desc = Stun 2 different people outside of the cult with the stun spell.
blood-cult-ritual-soul = New soul
blood-cult-ritual-soul-desc = Convert or imprison somebody on a rune of offering.
blood-cult-ritual-circle = Full circle
blood-cult-ritual-circle-desc = Fill the cult up to the limit of cultists.
blood-cult-ritual-servants = Servants of stone
blood-cult-ritual-servants-desc = Create constructs of 3 different kinds.
blood-cult-ritual-station = Blind station
blood-cult-ritual-station-desc = Disable 10 working cameras with the electromagnetic pulse spell.
blood-cult-ritual-command = Offering of the command
blood-cult-ritual-command-desc = Sacrifice a member of command on a rune of offering.
blood-cult-ritual-signs = Signs on the walls
blood-cult-ritual-signs-desc = Draw runes in 6 different places of the station.
blood-cult-ritual-tribute = Blood tribute
blood-cult-ritual-tribute-desc = Sacrifice 2 crew members on a rune of offering.

## Losing the faith
entity-effect-guidebook-blood-cult-deconvert =
    { $chance ->
        [1] Frees
        *[other] free
    } a blood cultist from Nar'Sie's influence after a minute
blood-cult-deconversion-start = Holy water burns away your bond with Nar'Sie! Get rid of it before a minute passes!
blood-cult-deconversion-stop = The burning stops. Nar'Sie still watches over you.
blood-cult-deconversion-scream = screams in agony!
blood-cult-deconversion-purge = The dagger draws holy water out of { $name }.
blood-cult-deconversion-speech-1 = Av'te Nar'Sie!
blood-cult-deconversion-speech-2 = Pa'lid Mors!
blood-cult-deconversion-speech-3 = INO INO ORA ANA!
blood-cult-deconversion-speech-4 = SAT ANA!
blood-cult-deconversion-speech-5 = Daim'niodeis Arc'iai Le'eones!
blood-cult-deconversion-speech-6 = R'ge Na'sie!
blood-cult-deconversion-speech-7 = Diabo us Vo'iscum!
blood-cult-deconversion-speech-8 = Eld' Mon Nobis!
blood-cult-deconversion-whisper-1 = Your blood remembers its oath.
blood-cult-deconversion-whisper-2 = Do not let them take you away from her.
blood-cult-deconversion-whisper-3 = The Geometer turns her gaze away from you.
blood-cult-deconversion-whisper-4 = There is nothing behind this light.
