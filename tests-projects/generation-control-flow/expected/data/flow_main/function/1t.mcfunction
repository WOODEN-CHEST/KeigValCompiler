execute store success score #kgvl kgvl.flow_1n if score #kgvl kgvl.flow_1m matches ..39
execute if score #kgvl kgvl.flow_1n matches 1 run function flow_main:1u
execute unless score #kgvl kgvl.flow_1n matches 1 run return 0
scoreboard players add #kgvl kgvl.flow_1m 3
function flow_main:1t
