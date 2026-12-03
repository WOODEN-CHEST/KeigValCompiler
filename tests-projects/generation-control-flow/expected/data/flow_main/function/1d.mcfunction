scoreboard players add #kgvl kgvl.flow_1b 1
scoreboard players operation #kgvl kgvl.flow_1d = #kgvl kgvl.flow_h
scoreboard players add #kgvl kgvl.flow_1d 20
execute if score #kgvl kgvl.flow_1b > #kgvl kgvl.flow_1d run return run function flow_main:1e
execute if score #kgvl kgvl.flow_1b matches 41.. run return run function flow_main:1f
return run function flow_main:1d
