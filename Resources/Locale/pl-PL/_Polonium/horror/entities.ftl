ent-MobEldritchHorror = pradawny horror
    .desc = Twoje oczy ledwo pojmują, na co patrzą.
    .gender = male
ent-PoloniumHorrorCaptiveMind = uwięziony umysł
    .desc = Umysł nosiciela, zamknięty na czas, gdy jego ciałem rusza coś innego.
    .gender = male
ent-HorrorEgg = dziwne jajo
    .desc = Miękkie, wilgotne i ciepłe. Żadna kura takich nie znosi.
ent-StatusEffectHorrorSugar = cukier przeciw pasożytom
ent-StatusEffectHorrorWeakness = osłabienie po złożeniu jaja
ent-AlertHorrorChemicalsSpriteView = { "" }
ent-MindRoleEldritchHorror = rola pradawnego horroru
ent-SpawnPointGhostEldritchHorror = { ent-BaseAntagSpawner }
    .desc = { ent-BaseAntagSpawner.desc }
    .suffix = Pradawny horror
ent-EldritchHorrorSpawn = { ent-BaseAntagGhostRoleRule }
    .desc = { ent-BaseAntagGhostRoleRule.desc }

## Zdolności
ent-ActionHorrorInfest = Wpełznij do głowy
    .desc = Wślizgnij się przez ucho do głowy kogoś obok. Na kogoś stojącego dalej, do 5 kratek, skoczysz. Potrzebujesz chwili bez ruchu. Szczelny hełm cię nie wpuści.
ent-ActionHorrorFaceLeap = Skok na twarz
    .desc = Skocz na twarz kogoś w pobliżu i trzymaj się 6 sekund. Oślepiony nie trafi ani ciebie, ani nikogo innego. Do głowy stamtąd nie wejdziesz. Na szczelnym hełmie tylko sobie posiedzisz.
ent-ActionHorrorLetGo = Zeskocz
    .desc = Puść twarz i uciekaj.
ent-ActionHorrorHide = Przywaruj
    .desc = Przypadnij do podłogi i chowaj się pod stołami i przedmiotami. Pełzniesz wtedy bezgłośnie, ale wolniej.
ent-ActionHorrorLeaveHost = Opuść nosiciela
    .desc = Wypełznij z głowy na podłogę. Nosiciel poczuje, że coś się w nim rusza. Użyj ponownie, żeby zostać.
ent-ActionHorrorChemicals = Wydziel substancję
    .desc = Nagródź nosiciela lekiem albo przypomnij mu trucizną, kto siedzi w jego głowie.
ent-ActionHorrorScanHost = Zbadaj nosiciela
    .desc = Sprawdź, w jakim stanie jest ciało, w którym mieszkasz, i co krąży w jego krwi.
ent-ActionHorrorTakeControl = Przejmij ciało
    .desc = Wbij macki w mózg nosiciela i rusz jego ciałem. Masz najwyżej 40 sekund, potem odpoczywasz 3 minuty. Tylko w przejętym ciele złożysz jajo.
ent-ActionHorrorLayEgg = Złóż jajo
    .desc = Zmuś ciało nosiciela, żeby zwymiotowało twoje jajo. Kosztuje 200 chemikaliów, niszczy mu mózg i odbiera siły. Przez jakiś czas każdy cios tego ciała chybia. Z jednego ciała wyciśniesz tylko jedno.
ent-ActionHorrorScream = { ent-ActionScream }
    .desc = { ent-ActionScream.desc }
ent-ActionHorrorReleaseControl = Oddaj ciało
    .desc = Wysuń macki z mózgu i zwróć ciało właścicielowi.
ent-ActionHorrorResistControl = Opieraj się
    .desc = Szarp się we własnej głowie, aż pasożyt puści.

## Operacja
ent-SurgeryStepRemoveEldritchHorror = Wyciągnij pasożyta
ent-SurgeryRemoveEldritchHorror = Usunięcie pasożyta z mózgu
    .desc = Wyciągnij pasożyta z mózgu pacjenta.

## Cele
ent-BaseHorrorObjective = { ent-BaseObjective }
    .desc = { ent-BaseObjective.desc }
ent-HorrorBroodObjective = Wyhoduj potomstwo
    .desc = Na koniec zmiany mają żyć co najmniej trzy horrory, licząc ciebie. Składaj jaja w przejętych ciałach i pilnuj, żeby nikt ich nie zniszczył, zanim ktoś się wykluje. Dojrzałe jajo liczy się jak żywy horror.
ent-HorrorSurviveObjective = Przetrwaj
    .desc = Pozostań przy życiu do końca zmiany.
