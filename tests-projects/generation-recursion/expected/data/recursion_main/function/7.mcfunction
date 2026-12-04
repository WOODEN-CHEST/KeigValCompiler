execute if score #kgvl kgvl.recursion_5 matches ..0 run return run scoreboard players get #kgvl kgvl.recursion_6
scoreboard players operation #kgvl kgvl.recursion_s = #kgvl kgvl.recursion_6
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_5
scoreboard players operation #kgvl kgvl.recursion_6 = #kgvl kgvl.recursion_5
scoreboard players remove #kgvl kgvl.recursion_6 1
scoreboard players operation #kgvl kgvl.recursion_5 = #kgvl kgvl.recursion_s
execute store result score #kgvl kgvl.recursion_t run function recursion_main:7
execute store result score #kgvl kgvl.recursion_5 run data get storage recursion:main Stack[-1].0
data remove storage recursion:main Stack[-1]
scoreboard players operation #kgvl kgvl.recursion_s = #kgvl kgvl.recursion_t
return run scoreboard players operation #kgvl kgvl.recursion_s -= #kgvl kgvl.recursion_5
