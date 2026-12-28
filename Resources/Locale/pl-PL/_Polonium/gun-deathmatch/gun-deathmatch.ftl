gun-deathmatch-title = Gun Deathmatch
gun-deathmatch-description = Poligon Syndykatu, każdy walczy z każdym. Co dwa, trzy zabójstwa dostajesz nową broń. Wygrywa ten, kto pierwszy zabije energetycznym sztyletem. Wolne miejsca na arenie zajmują boty.

gun-deathmatch-teams-title = Gun Deathmatch: drużyny
gun-deathmatch-teams-description = Syndykat przeciwko JSR na poligonie. Drużyna wspólnie zbiera punkty i razem dostaje nową broń. Wygrywa ta, która pierwsza zabije energetycznym sztyletem. Wolne miejsca w obu drużynach zajmują boty.

gun-deathmatch-hint = Zabijaj, żeby dostawać nową broń. Kto pierwszy zabije energetycznym sztyletem, wygrywa. Prawy przycisk myszy to cios nożem.

gun-deathmatch-hint-team = Twoja drużyna: { $team }. Punkty i broń macie wspólne. Zabijcie energetycznym sztyletem, żeby wygrać. Swoich nie zranisz.

gun-deathmatch-team-syndicate = Syndykat
gun-deathmatch-team-jsr = JSR

gun-deathmatch-vest-taken = Masz kamizelkę, chroni do śmierci

gun-deathmatch-bot-name = BOT { $name }

gun-deathmatch-admin-no-arena = Gun Deathmatch działa tylko na swoich arenach. Reguła została wyłączona.

gun-deathmatch-announce-leader = Nowy lider: { $player }
gun-deathmatch-announce-level = { $player } ma już poziom { $level }
gun-deathmatch-announce-winner = { $player } wygrywa mecz

hud-chatbox-channel-Kills = Zabójstwa

gun-deathmatch-hud-level = Poziom { $level } z { $last }
gun-deathmatch-hud-points = { $points } z { $cost } punktów
gun-deathmatch-hud-team = { $team }, poziom { $level }
gun-deathmatch-hud-team-level = { $team }, poziom { $level } z { $last }
gun-deathmatch-hud-team-points = { $points } z { $cost } punktów, twój wkład: { $earned }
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
gun-deathmatch-hud-scored-knife-team =
    { $points ->
        [0] { $victim }, nóż
       *[other] { $victim }, nóż: +{ $points }
    }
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
gun-deathmatch-results-team = [bold][color={ $color }]{ $team }[/color][/bold], poziom { $level }
gun-deathmatch-results-member = { $player }, punkty: { $points }, zabójstwa: { $kills }, śmierci: { $deaths }
gun-deathmatch-results-title-leaders = Łowca liderów: [bold]{ $players }[/bold], zabici liderzy: { $count }
gun-deathmatch-results-title-knife = Najlepszy z nożem: [bold]{ $players }[/bold], skradzione poziomy: { $count }
gun-deathmatch-results-title-knife-team = Najlepszy z nożem: [bold]{ $players }[/bold], zabójstwa nożem: { $count }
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
ent-ClothingBeltGunDeathmatchJsr = ładownica piersiowa JSR
    .desc = Taktyczna ładownica Jednostki Szybkiego Reagowania. Kieszenie są zaszyte.
ent-ClothingOuterGunDeathmatchJsr = kombinezon treningowy JSR
    .desc = Wygląda jak skafandr dowódcy JSR, ale w środku nie ma pancerza.
ent-ClothingHeadGunDeathmatchJsr = hełm treningowy JSR
    .desc = Wygląda jak hełm dowódcy JSR, ale niczego by nie zatrzymał.
ent-ClothingNeckGunDeathmatchVest = ciężka kamizelka
    .desc = Grube płyty zatrzymują część siły pocisków i wiązek. Pociski przeciwsprzętowe i noże nic sobie z nich nie robią.
ent-PickupGunDeathmatchVest = ciężka kamizelka
    .desc = Dotknij jej, żeby ją założyć. Zostaje do śmierci, a dwóch naraz nosić się nie da.
ent-SpawnPointGunDeathmatchBaseA = punkt odrodzenia drużyny
ent-SpawnPointGunDeathmatchBaseB = punkt odrodzenia drużyny
ent-SpawnPointGunDeathmatchVest = punkt odrodzenia kamizelki
ent-SpawnPointGunDeathmatchVestMiddle = środkowy punkt odrodzenia kamizelki
