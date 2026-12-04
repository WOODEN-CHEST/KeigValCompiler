execute if score #kgvl kgvl.flow_p matches 0 run return 1
execute if score #kgvl kgvl.flow_p matches ..-1 run return run function flow_main:1u
scoreboard players operation #kgvl kgvl.flow_1D = #kgvl kgvl.flow_p
scoreboard players remove #kgvl kgvl.flow_1D 1
return run function flow_main:1v
