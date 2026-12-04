scoreboard players add #kgvl kgvl.flow_1S 1
execute if score #kgvl kgvl.flow_1S > #kgvl kgvl.flow_x run return 1
execute unless score #kgvl kgvl.flow_1S matches ..9 run return 0
return run function flow_main:26
