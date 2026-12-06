defusable-examine-defused = { CAPITALIZE($name) } jest [color=lime]rozbrojona[/color].
defusable-examine-live =
    { CAPITALIZE($name) } [color=red]tyka[/color]. Pozostało: [color=red]{ $time } { $time ->
        [one] sekunda
        [few] sekundy
       *[other] sekund
    }[/color].
defusable-examine-live-display-off = { CAPITALIZE($name) } [color=red]tyka[/color], licznik jest chyba wyłączony.
defusable-examine-inactive = { CAPITALIZE($name) } jest [color=lime]nieaktywna[/color], ale wciąż można ją uzbroić.
defusable-examine-bolts =
    Śruby są { $down ->
        [true] [color=red]opuszczone[/color]
       *[false] [color=green]podniesione[/color]
    }.
