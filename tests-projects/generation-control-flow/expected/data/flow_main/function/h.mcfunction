execute unless score #kgvl kgvl.flow_K < #kgvl kgvl.flow_5 run return 0
scoreboard players operation #kgvl kgvl.flow_L += #kgvl kgvl.flow_K
scoreboard players add #kgvl kgvl.flow_K 1
function flow_main:h
