execute unless score #kgvl kgvl.flow_U < #kgvl kgvl.flow_6 run return 0
scoreboard players operation #kgvl kgvl.flow_V += #kgvl kgvl.flow_U
scoreboard players add #kgvl kgvl.flow_U 1
function flow_main:g
