execute if score #kgvl kgvl.recursion_d matches ..0 run return 1
scoreboard players operation #kgvl kgvl.recursion_w = #kgvl kgvl.recursion_d
scoreboard players remove #kgvl kgvl.recursion_w 1
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_d
execute store result storage recursion:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.recursion_w
scoreboard players operation #kgvl kgvl.recursion_d = #kgvl kgvl.recursion_w
execute store result score #kgvl kgvl.recursion_x run function recursion_main:b
execute store result score #kgvl kgvl.recursion_d run data get storage recursion:main Stack[-1].0
execute store result score #kgvl kgvl.recursion_w run data get storage recursion:main Stack[-1].1
scoreboard players operation #kgvl kgvl.recursion_x += #kgvl kgvl.recursion_w
function recursion_main:c
execute store result storage recursion:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.recursion_y
scoreboard players operation #kgvl kgvl.recursion_d = #kgvl kgvl.recursion_y
execute store result score #kgvl kgvl.recursion_z run function recursion_main:b
execute store result score #kgvl kgvl.recursion_y run data get storage recursion:main Stack[-1].1
data remove storage recursion:main Stack[-1]
return run scoreboard players operation #kgvl kgvl.recursion_z += #kgvl kgvl.recursion_y
