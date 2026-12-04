execute if score #kgvl kgvl.recursion_8 matches ..0 run return run scoreboard players get #kgvl kgvl.recursion_9
scoreboard players operation #kgvl kgvl.recursion_9 += #kgvl kgvl.recursion_8
scoreboard players remove #kgvl kgvl.recursion_8 1
return run function recursion_main:8
