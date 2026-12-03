scoreboard players add #kgvl kgvl.flow_S 7
execute if score #kgvl kgvl.flow_9 matches ..-1 run return 1
execute if score #kgvl kgvl.flow_9 matches 9.. run return run function flow_main:q
scoreboard players remove #kgvl kgvl.flow_S 2
