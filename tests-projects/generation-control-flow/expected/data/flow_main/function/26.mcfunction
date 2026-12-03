scoreboard players add #kgvl kgvl.flow_1K 1
execute if score #kgvl kgvl.flow_1K > #kgvl kgvl.flow_w run return 1
execute unless score #kgvl kgvl.flow_1K matches ..9 run return 0
return run function flow_main:26
