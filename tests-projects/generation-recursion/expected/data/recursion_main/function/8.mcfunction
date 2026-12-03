execute if score #kgvl kgvl.recursion_7 matches ..0 run return run scoreboard players get #kgvl kgvl.recursion_8
scoreboard players operation #kgvl kgvl.recursion_8 += #kgvl kgvl.recursion_7
scoreboard players remove #kgvl kgvl.recursion_7 1
return run function recursion_main:8
