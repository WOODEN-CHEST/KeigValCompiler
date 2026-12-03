execute if score #kgvl kgvl.recursion_b matches ..1 run return run scoreboard players get #kgvl kgvl.recursion_b
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_b
scoreboard players remove #kgvl kgvl.recursion_b 1
execute store result score #kgvl kgvl.recursion_t run function recursion_main:a
execute store result score #kgvl kgvl.recursion_b run data get storage recursion:main Stack[-1].0
execute store result storage recursion:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.recursion_t
scoreboard players remove #kgvl kgvl.recursion_b 2
execute store result score #kgvl kgvl.recursion_u run function recursion_main:a
execute store result score #kgvl kgvl.recursion_b run data get storage recursion:main Stack[-1].0
execute store result score #kgvl kgvl.recursion_t run data get storage recursion:main Stack[-1].1
data remove storage recursion:main Stack[-1]
scoreboard players operation #kgvl kgvl.recursion_v = #kgvl kgvl.recursion_t
scoreboard players operation #kgvl kgvl.recursion_v += #kgvl kgvl.recursion_u
return run scoreboard players operation #kgvl kgvl.recursion_v += #kgvl kgvl.recursion_b
