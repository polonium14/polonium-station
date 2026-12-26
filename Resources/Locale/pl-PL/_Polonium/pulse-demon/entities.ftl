ent-MobPulseDemon = demon impulsu
    .desc = Żywe wyładowanie z wyszczerzoną gębą. Kable wokół niego trzeszczą.
    .gender = male
ent-OrganPulsePacemaker = pulsujący rozrusznik
    .desc = Serce, które bije pięćdziesiąt razy na sekundę. Kto nosi je w sobie, tego nie razi prąd, a baterie, które ma przy sobie, ładują się same.
    .gender = male
ent-AlertPulseDemonChargeSpriteView = { "" }
ent-MindRolePulseDemon = rola demona impulsu
ent-SpawnPointGhostPulseDemon = { ent-BaseAntagSpawner }
    .desc = { ent-BaseAntagSpawner.desc }
    .suffix = Demon impulsu
ent-PulseDemonSpawn = { ent-BaseAntagGhostRoleRule }
    .desc = { ent-BaseAntagGhostRoleRule.desc }

## Zdolności
ent-ActionPulseDemonShop = Menu zdolności
    .desc = Kupuj i ulepszaj zdolności albo zmieniaj własne ciało. Płacisz przejętymi APC.
ent-ActionPulseDemonToggleDrain = Przełącz wysysanie
    .desc = Wysysaj baterie maszyn, w których siedzisz, albo zostaw je w spokoju. Puste APC cię zdradzi.
ent-ActionPulseDemonToggleSelfSustain = Przełącz samopodtrzymanie
    .desc = Wyjdź z kabli i pełznij po podłodze. Jesteś wtedy powolny, każdy cię widzi i tracisz zdrowie.
ent-ActionPulseDemonCamera = Następna kamera
    .desc = Spójrz przez następną kamerę zasilaną z przejętego APC, w którym siedzisz. Po ostatniej wracasz wzrokiem do APC.
ent-ActionPulseDemonWhisper = Demoniczny szept
    .desc = Przemów wprost do umysłu kogoś w pobliżu.
ent-ActionPulseDemonCableHop = Skok po kablach
    .desc = Przeskocz do innego kabla w promieniu 15 kratek. Iskra razi każdego, kto stoi jej na drodze, a ciebie widać przez 5 sekund. Kosztuje 200 kJ.
ent-ActionPulseDemonEmag = Elektromagnetyczna ingerencja
    .desc = Odblokuj ukryte funkcje maszyny zasilanej z przejętego APC, w którym siedzisz. Widać cię przez 10 sekund. Kosztuje 200 kJ.
ent-ActionPulseDemonEmp = Impuls elektromagnetyczny
    .desc = Wywołaj mały impuls niedaleko siebie albo kamery, przez którą patrzysz. Ciebie też zrani! Działa z przejętego APC, a potem widać cię przez 10 sekund. Kosztuje 300 kJ.
ent-ActionPulseDemonOverload = Przeciążenie maszyny
    .desc = Maszyna zasilana z przejętego APC, w którym siedzisz, wybuchnie po 5 sekundach, chyba że ktoś odetnie jej prąd. Widać cię przez 20 sekund. Kosztuje 500 kJ.
ent-ActionPulseDemonRemoteHijack = Zdalne przejęcie
    .desc = Zacznij przejmować APC oddalone o najwyżej 10 kratek. Do końca nie możesz się ruszyć. Kosztuje 200 kJ.
ent-ActionPulseDemonRemoteDrain = Zdalne wysysanie
    .desc = Wyssij naraz pięć razy więcej niż zwykle z APC, podstacji albo SMES-a w promieniu 10 kratek. Kosztuje 50 kJ.
ent-ActionPulseDemonToggleStrongShocks = Przełącz silne wstrząsy
    .desc = Twoje wstrząsy przebijają izolowane rękawice. Każdy taki kosztuje 200 kJ.

## Cele
ent-PulseDemonHijackObjective = { ent-BaseObjective }
    .desc = { ent-BaseObjective.desc }
ent-PulseDemonDrainObjective = { ent-BaseObjective }
    .desc = { ent-BaseObjective.desc }
ent-PulseDemonSurviveObjective = Przetrwaj
    .desc = Pozostań przy życiu do końca zmiany.
