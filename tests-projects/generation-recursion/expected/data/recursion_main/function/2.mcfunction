execute if score #kgvl kgvl.recursion_1 matches ..1 run return run scoreboard players get #kgvl kgvl.recursion_1
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_1
scoreboard players remove #kgvl kgvl.recursion_1 1
execute store result score #kgvl kgvl.recursion_g run function recursion_main:2
execute store result score #kgvl kgvl.recursion_1 run data get storage recursion:main Stack[-1].0
execute store result storage recursion:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.recursion_g
scoreboard players remove #kgvl kgvl.recursion_1 2
execute store result score #kgvl kgvl.recursion_h run function recursion_main:2
execute store result score #kgvl kgvl.recursion_g run data get storage recursion:main Stack[-1].1
data remove storage recursion:main Stack[-1]
return run scoreboard players operation #kgvl kgvl.recursion_g += #kgvl kgvl.recursion_h
