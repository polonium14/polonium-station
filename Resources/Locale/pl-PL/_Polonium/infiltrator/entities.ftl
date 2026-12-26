ent-MindRoleInfiltrator = rola infiltratora
ent-SpawnPointGhostInfiltrator = { ent-BaseAntagSpawner }
    .desc = { ent-BaseAntagSpawner.desc }
    .suffix = Infiltrator
ent-SpawnPointInfiltrator = infiltrator
    .desc = { ent-MarkerBase.desc }
ent-InfiltratorDeliveryPoint = dostawa sprzętu infiltratorów
    .desc = { ent-MarkerBase.desc }
ent-InfiltratorUplinkStore = łącze infiltratorów
ent-AlertInfiltratorLocatorSpriteView = { "" }
ent-InfiltratorsSpawn = { ent-BaseAntagGhostRoleRule }
    .desc = { ent-BaseAntagGhostRoleRule.desc }

## Sprzęt
ent-InfiltratorImplant = implant infiltratora
    .desc = Ten implant ukrywa łącze zespołu infiltratorów, lokalizator i zdalne sterowanie ich krążownikiem.
ent-ActionOpenInfiltratorImplant = Implant infiltratora
    .desc = Otwórz łącze, ustaw lokalizator albo steruj krążownikiem.
ent-AiHijackDevice = szeregowe urządzenie eksploitujące
    .desc = Dziwna płytka z plątaniną kabli. Powinna pasować do portu serwisowego rdzenia SI.
ent-InfiltratorPowerSink = pochłaniacz energii infiltratorów
    .desc = Pochłania gigantyczne ilości energii z sieci i wysyła je gdzie indziej. Ten model nie wybucha.
ent-ClothingOuterHardsuitInfiltrator = { ent-ClothingOuterHardsuitEngineering }
    .desc = { ent-ClothingOuterHardsuitEngineering.desc }
    .suffix = Kameleon
ent-InfiltratorAccessKit = zestaw dostępu
    .desc = Jednorazowy zapisywacz, który dodaje do karty ID dostęp i stanowisko zwykłego zawodu.

## Cele
ent-BaseInfiltratorObjective = { ent-BaseObjective }
    .desc = { ent-BaseObjective.desc }
ent-InfiltratorHijackAiObjective = Przejmij SI stacji
    .desc = Podepnij urządzenie czekające w bazie do rdzenia SI stacji i pilnuj go do końca przejęcia.
ent-InfiltratorEnergyObjective = Wyssij ze stacji energię
    .desc = Podłącz pochłaniacz czekający w bazie do kabli wysokiego napięcia stacji. Nie musisz zabierać go z powrotem.
ent-InfiltratorKidnapObjective = { ent-BaseTargetObjective }
    .desc = Trzymaj tę osobę żywą na krążowniku albo w bazie przez pięć minut. Potem przesłuchujący odeślą ją na stację.
ent-InfiltratorAssassinateObjective = { ent-BaseKillRandomObjective }
    .desc = Zrób to po cichu. Ta osoba ma być martwa, gdy kończysz misję.
ent-InfiltratorMaroonObjective = { ent-BaseKillRandomObjective }
    .desc = Dopilnuj, żeby ta osoba została na stacji, gdy odleci wahadłowiec ewakuacyjny. Nie musi zginąć.
