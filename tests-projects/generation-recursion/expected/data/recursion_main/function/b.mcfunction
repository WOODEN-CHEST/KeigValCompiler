execute if score #kgvl kgvl.recursion_e matches ..0 run return 1
scoreboard players operation #kgvl kgvl.recursion_x = #kgvl kgvl.recursion_e
scoreboard players remove #kgvl kgvl.recursion_x 1
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_e
execute store result storage recursion:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.recursion_x
scoreboard players operation #kgvl kgvl.recursion_e = #kgvl kgvl.recursion_x
execute store result score #kgvl kgvl.recursion_y run function recursion_main:b
execute store result score #kgvl kgvl.recursion_e run data get storage recursion:main Stack[-1].0
execute store result score #kgvl kgvl.recursion_x run data get storage recursion:main Stack[-1].1
scoreboard players operation #kgvl kgvl.recursion_y += #kgvl kgvl.recursion_x
function recursion_main:c
execute store result storage recursion:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.recursion_z
scoreboard players operation #kgvl kgvl.recursion_e = #kgvl kgvl.recursion_z
execute store result score #kgvl kgvl.recursion_A run function recursion_main:b
execute store result score #kgvl kgvl.recursion_z run data get storage recursion:main Stack[-1].1
data remove storage recursion:main Stack[-1]
return run scoreboard players operation #kgvl kgvl.recursion_A += #kgvl kgvl.recursion_z
