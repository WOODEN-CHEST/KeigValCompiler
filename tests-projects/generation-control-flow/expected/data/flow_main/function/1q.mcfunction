execute store success score #kgvl kgvl.flow_1p if score #kgvl kgvl.flow_1o matches ..39
execute if score #kgvl kgvl.flow_1p matches 1 run function flow_main:1r
execute unless score #kgvl kgvl.flow_1p matches 1 run return 0
scoreboard players add #kgvl kgvl.flow_1o 3
function flow_main:1q
