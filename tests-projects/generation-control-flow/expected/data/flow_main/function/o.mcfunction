scoreboard players add #kgvl kgvl.flow_U 7
execute if score #kgvl kgvl.flow_9 matches ..-1 run return 1
execute if score #kgvl kgvl.flow_9 matches 9.. run return run function flow_main:p
scoreboard players remove #kgvl kgvl.flow_U 2
