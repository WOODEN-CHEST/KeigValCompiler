execute if score #kgvl kgvl.recursion_i matches ..0 run return 0
scoreboard players operation #kgvl kgvl.recursion_o = #kgvl kgvl.recursion_i
execute store result score #kgvl kgvl.recursion_p run function recursion_main:6
scoreboard players operation #kgvl kgvl.recursion_p -= #kgvl kgvl.recursion_i
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_p
scoreboard players operation #kgvl kgvl.recursion_3 = #kgvl kgvl.recursion_p
scoreboard players remove #kgvl kgvl.recursion_3 1
execute store result score #kgvl kgvl.recursion_q run function recursion_main:3
execute store result score #kgvl kgvl.recursion_p run data get storage recursion:main Stack[-1].0
data remove storage recursion:main Stack[-1]
return run scoreboard players operation #kgvl kgvl.recursion_q -= #kgvl kgvl.recursion_p
