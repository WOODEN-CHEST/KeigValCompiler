execute unless score #kgvl kgvl.fibonacci_1 matches ..15 run return 0
scoreboard players operation #kgvl kgvl.fibonacci_4 = #kgvl kgvl.fibonacci_1
execute store result score #kgvl kgvl.fibonacci_3 run function fibonacci_main:5
tellraw @a ["","FibLoop(",{score:{name:"#kgvl",objective:"kgvl.fibonacci_1"}},") = ",{score:{name:"#kgvl",objective:"kgvl.fibonacci_3"}}]
scoreboard players add #kgvl kgvl.fibonacci_1 1
function fibonacci_main:3
