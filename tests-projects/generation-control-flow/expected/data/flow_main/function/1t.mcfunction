execute if score #kgvl kgvl.flow_o matches 0 run return 1
execute if score #kgvl kgvl.flow_o matches ..-1 run return run function flow_main:1u
scoreboard players operation #kgvl kgvl.flow_1v = #kgvl kgvl.flow_o
scoreboard players remove #kgvl kgvl.flow_1v 1
return run function flow_main:1v
