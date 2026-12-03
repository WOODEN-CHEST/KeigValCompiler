scoreboard players add #kgvl kgvl.flow_1I 1
execute if score #kgvl kgvl.flow_1I > #kgvl kgvl.flow_w run return 1
execute unless score #kgvl kgvl.flow_1I matches ..9 run return 0
return run function flow_main:29
