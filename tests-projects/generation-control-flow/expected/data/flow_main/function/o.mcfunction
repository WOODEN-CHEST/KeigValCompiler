scoreboard players add #kgvl kgvl.flow_12 7
execute if score #kgvl kgvl.flow_a matches ..-1 run return 1
execute if score #kgvl kgvl.flow_a matches 9.. run return run function flow_main:p
scoreboard players remove #kgvl kgvl.flow_12 2
