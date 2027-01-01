# Podręcznik: instrukcje dla agentów AI

Uzupełnienie [głównego AGENTS.md](../../AGENTS.md) o zasady pracy ze stronami podręcznika (guidebooka).

Wszystko nowe, co pasuje do któregoś działu podręcznika (guidebooka), opisz w nim w tym samym PR: antagonistę, rolę, odczynnik, maszynę inżynieryjną albo medyczną, nową mechanikę działu. Podręcznik to dla graczy główne źródło wiedzy o grze, więc treść bez opisu jest dla nich niewidoczna albo niezrozumiała. Jeśli nie wiesz, czy coś pasuje do podręcznika, zapytaj użytkownika.

- Strony Polonium to polskie dokumenty XML w `Resources/ServerInfo/_Polonium/Guidebook/`, w folderach działów (`Antagonist/`, `Engineering/`, `Medical/` i inne). Zwykle wystarczy dopisać nowość na istniejącej stronie działu: encję pokazuje `<GuideEntityEmbed Entity="IdPrototypu"/>`, a pod nią opisz, do czego służy i jak jej używać.
- Odczynniki i przepisy kuchenne trafiają do podręcznika automatycznie według pola `group` (`<GuideReagentGroupEmbed>`, `<GuideMicrowaveGroupEmbed>`). Nadaj im grupę, którą podręcznik wyświetla (np. `Medicine`, `Toxins`, `Elements`), i uzupełnij opisy w FTL. Nietypowe działanie opisz dodatkowo na stronie działu.
- Osobna strona to prototyp `guideEntry` w `Resources/Prototypes/_Polonium/Guidebook/` z nazwą jako kluczem FTL (`en-US` i `pl-PL`). Jego ID dopisz do `children` strony nadrzędnej. Jeśli strona nadrzędna jest w pliku spoza `_Polonium`, oznacz tę zmianę komentarzem `# Polonium:`.
- Encjom opisanym w podręczniku dodaj komponent `GuideHelp` z ID strony, żeby gracz mógł ją otworzyć prosto z gry.
- Treść stron piszemy po polsku bezpośrednio w XML. Nazwy stron (`guideEntry`) oraz opisy odczynników i potraw, które podręcznik pokazuje automatycznie, zostają w FTL.
- Nazwy w podręczniku są takie same jak w grze. Poprawność stron sprawdza test `GuideEntryPrototypeTests`.
