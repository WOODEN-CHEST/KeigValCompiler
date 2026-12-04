execute store success score #kgvl kgvl.flow_1x if score #kgvl kgvl.flow_1w matches ..39
execute if score #kgvl kgvl.flow_1x matches 1 run function flow_main:1r
execute unless score #kgvl kgvl.flow_1x matches 1 run return 0
scoreboard players add #kgvl kgvl.flow_1w 3
function flow_main:1q
