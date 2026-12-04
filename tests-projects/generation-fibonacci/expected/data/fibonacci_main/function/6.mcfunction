execute unless score #kgvl kgvl.fibonacci_a < #kgvl kgvl.fibonacci_5 run return 0
scoreboard players operation #kgvl kgvl.fibonacci_b = #kgvl kgvl.fibonacci_8
scoreboard players operation #kgvl kgvl.fibonacci_b += #kgvl kgvl.fibonacci_9
scoreboard players operation #kgvl kgvl.fibonacci_8 = #kgvl kgvl.fibonacci_9
scoreboard players operation #kgvl kgvl.fibonacci_9 = #kgvl kgvl.fibonacci_b
scoreboard players add #kgvl kgvl.fibonacci_a 1
function fibonacci_main:6
