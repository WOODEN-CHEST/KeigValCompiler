execute unless score #kgvl kgvl.fibonacci_9 < #kgvl kgvl.fibonacci_4 run return 0
scoreboard players operation #kgvl kgvl.fibonacci_a = #kgvl kgvl.fibonacci_7
scoreboard players operation #kgvl kgvl.fibonacci_a += #kgvl kgvl.fibonacci_8
scoreboard players operation #kgvl kgvl.fibonacci_7 = #kgvl kgvl.fibonacci_8
scoreboard players operation #kgvl kgvl.fibonacci_8 = #kgvl kgvl.fibonacci_a
scoreboard players add #kgvl kgvl.fibonacci_9 1
function fibonacci_main:6
