alerts-overeaten-name = [color=yellow]Overeaten[/color]
alerts-overeaten-desc = You've eaten too much and it slows you down a little. Give your stomach some time.
alerts-overstuffed-name = [color=red]Overstuffed[/color]
alerts-overstuffed-desc = You can barely move. If you keep eating, you will vomit.

overeating-examine-overeaten = { CAPITALIZE(SUBJECT($entity)) } { CONJUGATE-BASIC($entity, "look", "looks") } like { SUBJECT($entity) } ate too much.
overeating-examine-overstuffed = { CAPITALIZE(SUBJECT($entity)) } { CONJUGATE-BASIC($entity, "look", "looks") } ready to burst from overeating!

overeating-popup-overeaten = You've eaten too much. Moving feels heavier.
overeating-popup-overstuffed = You're overstuffed! A little more and you will vomit.
overeating-popup-vomit = Your stomach gives up! You can't eat anything for a while.
overeating-popup-refuse = You feel sick at the very thought of eating. Wait a few minutes.
overeating-popup-refuse-other = { CAPITALIZE(THE($target)) } can't eat after vomiting from overeating. Wait a few minutes.
