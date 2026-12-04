execute if score #kgvl kgvl.recursion_b matches ..0 run return 0
data modify storage recursion:main Stack append value {}
execute store result storage recursion:main Stack[-1].0 int 1 run scoreboard players get #kgvl kgvl.recursion_b
scoreboard players remove #kgvl kgvl.recursion_b 1
function recursion_main:9
execute store result score #kgvl kgvl.recursion_b run data get storage recursion:main Stack[-1].0
data remove storage recursion:main Stack[-1]
scoreboard players remove #kgvl kgvl.recursion_b 2
function recursion_main:9
