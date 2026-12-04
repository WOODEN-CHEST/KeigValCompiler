execute if score #kgvl kgvl.recursion_c matches ..1 run return run scoreboard players get #kgvl kgvl.recursion_c
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_c
scoreboard players remove #kgvl kgvl.recursion_c 1
execute store result score #kgvl kgvl.recursion_u run function recursion_main:a
execute store result score #kgvl kgvl.recursion_c run data get storage recursion:main Stack[-1].0
execute store result storage recursion:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.recursion_u
scoreboard players remove #kgvl kgvl.recursion_c 2
execute store result score #kgvl kgvl.recursion_v run function recursion_main:a
execute store result score #kgvl kgvl.recursion_c run data get storage recursion:main Stack[-1].0
execute store result score #kgvl kgvl.recursion_u run data get storage recursion:main Stack[-1].1
data remove storage recursion:main Stack[-1]
scoreboard players operation #kgvl kgvl.recursion_w = #kgvl kgvl.recursion_u
scoreboard players operation #kgvl kgvl.recursion_w += #kgvl kgvl.recursion_v
return run scoreboard players operation #kgvl kgvl.recursion_w += #kgvl kgvl.recursion_c
