execute unless score #kgvl kgvl.flow_11 matches ..29 run return 0
scoreboard players add #kgvl kgvl.flow_11 1
execute if score #kgvl kgvl.flow_11 matches 4.. if function flow_main:11 run return run scoreboard players get #kgvl kgvl.flow_13
return run function flow_main:10
