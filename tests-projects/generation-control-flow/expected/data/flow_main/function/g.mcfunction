execute unless score #kgvl kgvl.flow_M < #kgvl kgvl.flow_5 run return 0
scoreboard players operation #kgvl kgvl.flow_N += #kgvl kgvl.flow_M
scoreboard players add #kgvl kgvl.flow_M 1
function flow_main:g
