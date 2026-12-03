execute unless score #kgvl kgvl.fibonacci_0 matches ..15 run return 0
scoreboard players operation #kgvl kgvl.fibonacci_2 = #kgvl kgvl.fibonacci_0
execute store result score #kgvl kgvl.fibonacci_3 run function fibonacci_main:4
tellraw @a ["","Fib(",{score:{name:"#kgvl",objective:"kgvl.fibonacci_0"}},") = ",{score:{name:"#kgvl",objective:"kgvl.fibonacci_3"}}]
scoreboard players add #kgvl kgvl.fibonacci_0 1
function fibonacci_main:2
