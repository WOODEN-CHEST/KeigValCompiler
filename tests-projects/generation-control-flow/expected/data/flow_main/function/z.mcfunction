execute unless score #kgvl kgvl.flow_1b matches ..29 run return 0
scoreboard players add #kgvl kgvl.flow_1b 1
execute if score #kgvl kgvl.flow_1b matches 4.. if function flow_main:10 run return run scoreboard players get #kgvl kgvl.flow_1d
return run function flow_main:z
