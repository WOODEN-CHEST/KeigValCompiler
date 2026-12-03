execute if score #kgvl kgvl.recursion_4 matches ..0 run return run scoreboard players get #kgvl kgvl.recursion_5
scoreboard players operation #kgvl kgvl.recursion_r = #kgvl kgvl.recursion_5
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_4
scoreboard players operation #kgvl kgvl.recursion_5 = #kgvl kgvl.recursion_4
scoreboard players remove #kgvl kgvl.recursion_5 1
scoreboard players operation #kgvl kgvl.recursion_4 = #kgvl kgvl.recursion_r
execute store result score #kgvl kgvl.recursion_s run function recursion_main:7
execute store result score #kgvl kgvl.recursion_4 run data get storage recursion:main Stack[-1].0
data remove storage recursion:main Stack[-1]
scoreboard players operation #kgvl kgvl.recursion_r = #kgvl kgvl.recursion_s
return run scoreboard players operation #kgvl kgvl.recursion_r -= #kgvl kgvl.recursion_4
