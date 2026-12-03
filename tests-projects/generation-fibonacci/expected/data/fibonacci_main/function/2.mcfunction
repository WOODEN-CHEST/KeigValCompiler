execute unless score #kgvl kgvl.fibonacci_1 matches ..15 run return 0
scoreboard players operation #kgvl kgvl.fibonacci_2 = #kgvl kgvl.fibonacci_1
execute store result score #kgvl kgvl.fibonacci_3 run function fibonacci_main:3
scoreboard players operation #kgvl kgvl.fibonacci_4 = #kgvl kgvl.fibonacci_1
execute store result score #kgvl kgvl.fibonacci_5 run function fibonacci_main:4
execute unless score #kgvl kgvl.fibonacci_3 = #kgvl kgvl.fibonacci_5 run scoreboard players add #kgvl kgvl.fibonacci_0 1
scoreboard players add #kgvl kgvl.fibonacci_1 1
function fibonacci_main:2
