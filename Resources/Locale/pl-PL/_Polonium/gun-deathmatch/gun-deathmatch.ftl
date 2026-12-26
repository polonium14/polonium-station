gun-deathmatch-title = Gun Deathmatch
gun-deathmatch-description = Poligon Syndykatu, każdy walczy z każdym. Co dwa, trzy zabójstwa dostajesz nową broń. Wygrywa ten, kto pierwszy zabije energetycznym sztyletem. Wolne miejsca na arenie zajmują boty.

gun-deathmatch-hint = Zabijaj, żeby dostawać nową broń. Kto pierwszy zabije energetycznym sztyletem, wygrywa. Prawy przycisk myszy to cios nożem.

gun-deathmatch-bot-name = BOT { $name }

gun-deathmatch-admin-no-arena = Gun Deathmatch działa tylko na swoich arenach. Reguła została wyłączona.

gun-deathmatch-announce-leader = Nowy lider: { $player }
gun-deathmatch-announce-level = { $player } ma już poziom { $level }
gun-deathmatch-announce-winner = { $player } wygrywa mecz

hud-chatbox-channel-Kills = Zabójstwa

gun-deathmatch-hud-level = Poziom { $level } z { $last }
gun-deathmatch-hud-points = { $points } z { $cost } punktów
gun-deathmatch-hud-finale = Zabij sztyletem, żeby wygrać
gun-deathmatch-hud-next = Dalej: { $weapon }
gun-deathmatch-hud-leader = Lider: { $player }, poziom { $level }
gun-deathmatch-hud-tie = Najwyższy poziom: { $level }
gun-deathmatch-hud-scored-kill =
    { $points ->
        [0] { $victim }
       *[other] { $victim }, +{ $points }
    }
gun-deathmatch-hud-scored-assist =
    { $points ->
        [0] Asysta: { $victim }
       *[other] Asysta: { $victim }, +{ $points }
    }
gun-deathmatch-hud-scored-knife = Poziom skradziony: { $victim }
gun-deathmatch-hud-level-up = Poziom { $level }: { $weapon }
gun-deathmatch-hud-level-lost = Tracisz poziom: { $weapon }

gun-deathmatch-death-title = Zabójca: { $player }
gun-deathmatch-death-weapon = Poziom { $level }, { $weapon }
gun-deathmatch-death-knife = Poziom { $level }, nóż
gun-deathmatch-death-health = Pozostałe zdrowie zabójcy: { $health }
gun-deathmatch-death-both = Zabójca też zginął
gun-deathmatch-death-alone = Giniesz z własnej winy
gun-deathmatch-death-penalty = Tracisz część punktów, poziom zostaje
gun-deathmatch-death-respawn =
    Powrót za { $seconds } { $seconds ->
        [one] sekundę
        [few] sekundy
       *[other] sekund
    }

gun-deathmatch-results-winner = [bold]Mecz wygrywa { $player }[/bold]
gun-deathmatch-results-first = { $place }. [bold]{ $player }[/bold], poziom { $level }, zabójstwa: { $kills }, śmierci: { $deaths }
gun-deathmatch-results-line = { $place }. { $player }, poziom { $level }, zabójstwa: { $kills } (zabrakło { $missing }), śmierci: { $deaths }
gun-deathmatch-results-title-leaders = Łowca liderów: [bold]{ $players }[/bold], zabici liderzy: { $count }
gun-deathmatch-results-title-knife = Najlepszy z nożem: [bold]{ $players }[/bold], skradzione poziomy: { $count }
gun-deathmatch-results-title-assists = Najwięcej asyst: [bold]{ $players }[/bold], asysty: { $count }

gun-deathmatch-rematch-title = Jeszcze jeden mecz Gun Deathmatch?
gun-deathmatch-rematch-yes = Tak, gramy dalej
gun-deathmatch-rematch-no = Nie

ent-ActionGunDeathmatchReload = Przeładuj
    .desc = Uzupełnia amunicję w broni. Dzieje się to też samo, gdy skończą się naboje.
ent-ActionGunDeathmatchDash = Zryw
    .desc = Skok o cztery kratki w kierunku, w którym patrzysz.
ent-ClothingBeltGunDeathmatchSyndicate = ładownica piersiowa
    .desc = Taktyczna ładownica Syndykatu. Kieszenie są zaszyte.
