execute if score #kgvl kgvl.recursion_0 matches ..1 run return run scoreboard players get #kgvl kgvl.recursion_0
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_0
scoreboard players remove #kgvl kgvl.recursion_0 1
execute store result score #kgvl kgvl.recursion_f run function recursion_main:2
execute store result score #kgvl kgvl.recursion_0 run data get storage recursion:main Stack[-1].0
execute store result storage recursion:main Stack[-1].1 int 1 run scoreboard players get #kgvl kgvl.recursion_f
scoreboard players remove #kgvl kgvl.recursion_0 2
execute store result score #kgvl kgvl.recursion_g run function recursion_main:2
execute store result score #kgvl kgvl.recursion_f run data get storage recursion:main Stack[-1].1
data remove storage recursion:main Stack[-1]
return run scoreboard players operation #kgvl kgvl.recursion_f += #kgvl kgvl.recursion_g
