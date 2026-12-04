execute if score #kgvl kgvl.recursion_3 matches ..0 run return 1
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_3
scoreboard players operation #kgvl kgvl.recursion_i = #kgvl kgvl.recursion_3
scoreboard players remove #kgvl kgvl.recursion_i 1
execute store result score #kgvl kgvl.recursion_j run function recursion_main:5
execute store result score #kgvl kgvl.recursion_3 run data get storage recursion:main Stack[-1].0
execute store result storage recursion:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.recursion_j
scoreboard players operation #kgvl kgvl.recursion_i = #kgvl kgvl.recursion_3
scoreboard players remove #kgvl kgvl.recursion_i 2
execute store result score #kgvl kgvl.recursion_k run function recursion_main:5
execute store result score #kgvl kgvl.recursion_j run data get storage recursion:main Stack[-1].1
data remove storage recursion:main Stack[-1]
scoreboard players operation #kgvl kgvl.recursion_l = #kgvl kgvl.recursion_j
return run function recursion_main:4
