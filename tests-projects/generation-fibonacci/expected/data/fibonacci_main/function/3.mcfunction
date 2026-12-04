execute unless score #kgvl kgvl.fibonacci_2 matches ..15 run return 0
scoreboard players operation #kgvl kgvl.fibonacci_5 = #kgvl kgvl.fibonacci_2
execute store result score #kgvl kgvl.fibonacci_4 run function fibonacci_main:5
tellraw @a ["","FibLoop(",{score:{name:"#kgvl",objective:"kgvl.fibonacci_2"}},") = ",{score:{name:"#kgvl",objective:"kgvl.fibonacci_4"}}]
scoreboard players add #kgvl kgvl.fibonacci_2 1
function fibonacci_main:3
