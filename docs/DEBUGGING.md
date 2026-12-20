# Debugging the combat loop

Open the Godot overlay with Tab. It shows state, current ability, generation, pending action, state ticks, health/stamina, cooldowns, hits and the recent trace. Pause with P; a paused scene does not step the combat clock. R resets the scene and model together.

1. **Interrupted attack:** compare the generation before and after Stagger/Cancelled. CurrentAttack must be null after interruption. If a collision callback arrives later, pass the old token unchanged; NoActiveAttack is expected. Check that the old pending action does not survive. Costs are not refunded.
2. **Expired pending input:** check the tick of Buffered/Replaced and the upcoming Idle deadline. The pending slot expires at the deadline, before it can commit at that same tick. Pressing the same ability repeatedly does not lengthen that window. Distinguish Expired from Rejected, which signals availability, resource or cooldown failure.
3. **Duplicate hit:** replay contacts against A, B and A using the same token. A second A normally returns Duplicate and its health does not change. Check stable IDs and whether the skill explicitly allows multi-hit with minimum spacing. A miss outside range should not be mistaken for a consumed hit.

Keep a replay file with one batch per line, optionally naming one input before that batch. Use the same initial conditions and sequence to reproduce. The included training.replay is a runnable example. For a fine-grained case, use repeated one-tick batches or a focused xUnit test. Record the SDK, build configuration, tick sequence, expected state and actual trace when reporting defects.
