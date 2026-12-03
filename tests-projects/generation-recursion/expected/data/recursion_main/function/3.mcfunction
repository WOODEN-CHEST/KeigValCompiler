execute if score #kgvl kgvl.recursion_2 matches ..0 run return 1
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_2
scoreboard players operation #kgvl kgvl.recursion_h = #kgvl kgvl.recursion_2
scoreboard players remove #kgvl kgvl.recursion_h 1
execute store result score #kgvl kgvl.recursion_i run function recursion_main:5
execute store result score #kgvl kgvl.recursion_2 run data get storage recursion:main Stack[-1].0
execute store result storage recursion:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.recursion_i
scoreboard players operation #kgvl kgvl.recursion_h = #kgvl kgvl.recursion_2
scoreboard players remove #kgvl kgvl.recursion_h 2
execute store result score #kgvl kgvl.recursion_j run function recursion_main:5
execute store result score #kgvl kgvl.recursion_i run data get storage recursion:main Stack[-1].1
data remove storage recursion:main Stack[-1]
scoreboard players operation #kgvl kgvl.recursion_k = #kgvl kgvl.recursion_i
return run function recursion_main:4
