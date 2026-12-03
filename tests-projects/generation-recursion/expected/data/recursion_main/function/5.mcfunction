execute if score #kgvl kgvl.recursion_h matches ..0 run return 0
scoreboard players operation #kgvl kgvl.recursion_n = #kgvl kgvl.recursion_h
execute store result score #kgvl kgvl.recursion_o run function recursion_main:6
scoreboard players operation #kgvl kgvl.recursion_o -= #kgvl kgvl.recursion_h
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_o
scoreboard players operation #kgvl kgvl.recursion_2 = #kgvl kgvl.recursion_o
scoreboard players remove #kgvl kgvl.recursion_2 1
execute store result score #kgvl kgvl.recursion_p run function recursion_main:3
execute store result score #kgvl kgvl.recursion_o run data get storage recursion:main Stack[-1].0
data remove storage recursion:main Stack[-1]
return run scoreboard players operation #kgvl kgvl.recursion_p -= #kgvl kgvl.recursion_o
