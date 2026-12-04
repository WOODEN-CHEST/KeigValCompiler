scoreboard players add #kgvl kgvl.flow_Y 1
execute if score #kgvl kgvl.flow_Y matches 3 run return run function flow_main:j
execute if score #kgvl kgvl.flow_Y > #kgvl kgvl.flow_8 run return 0
scoreboard players operation #kgvl kgvl.flow_Z += #kgvl kgvl.flow_Y
execute if score #kgvl kgvl.flow_Y matches ..11 run function flow_main:i
