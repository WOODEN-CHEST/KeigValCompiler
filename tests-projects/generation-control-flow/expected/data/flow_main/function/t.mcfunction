execute unless score #kgvl kgvl.flow_Y matches ..19 run return 0
execute store success score #kgvl kgvl.flow_X unless score #kgvl kgvl.flow_X matches 1
execute if score #kgvl kgvl.flow_Y = #kgvl kgvl.flow_b run return run function flow_main:u
scoreboard players operation #kgvl kgvl.flow_Z = #kgvl kgvl.flow_b
scoreboard players add #kgvl kgvl.flow_Z 5
execute if score #kgvl kgvl.flow_Y > #kgvl kgvl.flow_Z run return 0
execute if score #kgvl kgvl.flow_X matches 1 if function flow_main:v run return 0
scoreboard players add #kgvl kgvl.flow_W 1
scoreboard players add #kgvl kgvl.flow_Y 1
function flow_main:t
