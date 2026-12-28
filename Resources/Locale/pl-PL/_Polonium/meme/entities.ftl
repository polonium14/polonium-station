ent-MobMemeticAnomaly = anomalia memetyczna
    .desc = Myśl, która nie jest twoja.
    .gender = female
ent-MemeCaptiveMind = uwięziony umysł
    .desc = Umysł nosiciela, zamknięty na czas, gdy jego ciałem rusza ktoś inny.
    .gender = male
ent-MindRoleMeme = rola anomalii memetycznej
ent-MindRoleMemeAgent = rola wolnego agenta anomalii memetycznej
ent-SpawnPointGhostMeme = { ent-BaseAntagSpawner }
    .desc = { ent-BaseAntagSpawner.desc }
    .suffix = Anomalia memetyczna
ent-BaseMemeRule = { ent-BaseGameRule }
    .desc = { ent-BaseGameRule.desc }
ent-Meme = { ent-BaseMemeRule }
    .desc = { ent-BaseMemeRule.desc }
ent-MemeSpawn = { ent-BaseAntagGhostRoleRule }
    .desc = { ent-BaseAntagGhostRoleRule.desc }

## Zdolności
ent-ActionMemePhrases = Zaatakuj umysł
    .desc = Nękaj ofiarę omamami, aby osłabić jej rozum i później zawładnąć jej umysłem. Wybierz podsłuchane zdanie i kliknij osobę, która ma je usłyszeć. Trzeci omam otworzy przed tobą jej umysł.
ent-ActionMemePeople = Twoi ludzie
    .desc = Policz umysły, w których wciąż się tlisz. Tych, w których zapuściłaś korzenie, widzisz na radarze i wrócisz do nich jednym skokiem z każdej odległości.
ent-ActionMemeTransfer = Przejście
    .desc = Porzuć dotychczasową powłokę i wślizgnij się do umysłu kogoś, kto stoi najwyżej 2 kratki dalej. Wpuści cię tylko ofiara złamana omamami albo ktoś, kto już nosi twój ślad. Koszt: 20 NW, przy powrocie do śladu o połowę mniej.
ent-ActionMemeRoot = Zapuść korzenie
    .desc = Wrośnij głębiej w umysł nosiciela, gdy niczego się nie spodziewa. Ślad powiększy się bez jego zgody. Poczuje cię dopiero wtedy, gdy się w nim zakorzenisz.
ent-ActionMemeMishear = Przesłyszenie
    .desc = Zatruj słowa, które docierają do nosiciela. Kliknij kogoś obok niego i przez minutę przekręcaj słowa tej osoby. Reszta usłyszy prawdę. Pierwsza zmiana kosztuje 40 NW, dwie następne po 20 NW.
ent-ActionMemeBorrowMouth = Usta nosiciela
    .desc = Przemów cudzymi ustami. Następne twoje zdanie wypowie nosiciel, na głos, szeptem albo przez radio, choć wcale nie chciał nic mówić. Od razu to zauważy.
ent-ActionMemeHeal = Zasklep rany
    .desc = Skuś nosiciela obietnicą ulgi. Jeśli ulegnie, jego lekkie rany zamkną się w pół minuty i wrośniesz w niego głębiej. Zapłacisz dopiero wtedy.
ent-ActionMemePainless = Usuń ból
    .desc = Zaoferuj nosicielowi minutę błogiego odrętwienia. Kto przyjmie ten dar, przestanie czuć ból i sam wpuści cię głębiej. Zapłacisz dopiero, gdy się zgodzi.
ent-ActionMemeSpasm = Skurcz bólowy
    .desc = Przypomnij nosicielowi, kto tu rządzi. Ból przeszyje całe jego ciało i wyrwie mu z gardła krzyk, który usłyszą wszyscy wokół.
ent-ActionMemeStupor = Osłupienie
    .desc = Zamknij nosiciela w koszmarze na jawie. Przez 10 sekund będzie wszystko widział i słyszał, ale nie zrobi kroku i nie wykrztusi słowa.
ent-ActionMemeTakeControl = Przejmij ciało
    .desc = Zepchnij właściciela na dno jego własnej głowy i rusz jego ciałem. Masz najwyżej 40 sekund, zanim się wyrwie. Działa tylko na tych, w których się zakorzeniłaś.
ent-ActionMemeReleaseControl = Oddaj ciało
    .desc = Poluzuj uścisk i zwróć ciało właścicielowi.
ent-ActionMemeResist = Opieraj się
    .desc = Szarp się we własnej głowie, aż intruz osłabnie. Każda próba przybliża cię do wolności i widać ją z zewnątrz.

## Efekty
ent-StatusEffectMemeSpasm = skurcz bólowy
ent-StatusEffectMemeStupor = osłupienie

## Cele
ent-MemeInfectHeadObjective = { ent-BaseTargetObjective }
    .desc = Ten umysł ma należeć do ciebie. Na koniec zmiany jego właściciel musi żyć i nosić twój ślad albo ciebie samą. Tarczę umysłu trzeba najpierw wyjąć, potem może wrócić na miejsce.
ent-MemeEvacuateObjective = { ent-BaseObjective }
    .desc = Opuść stację w cudzych głowach. Liczy się każdy żywy człowiek z twoim śladem na promie ewakuacyjnym, także obecny nosiciel. Kajdanki nie przeszkadzają.
ent-MemeKillObjective = { ent-BaseKillRandomObjective }
    .desc = Ten umysł jest dla ciebie zamknięty, więc musi zgasnąć. Znajdź cudze ręce, które to zrobią. Na koniec zmiany cel ma być martwy.
