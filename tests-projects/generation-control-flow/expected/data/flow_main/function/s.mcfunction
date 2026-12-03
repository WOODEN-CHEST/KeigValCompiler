execute unless score #kgvl kgvl.flow_10 matches ..19 run return 0
execute store success score #kgvl kgvl.flow_Z unless score #kgvl kgvl.flow_Z matches 1
execute if score #kgvl kgvl.flow_10 = #kgvl kgvl.flow_b run return run function flow_main:t
scoreboard players operation #kgvl kgvl.flow_11 = #kgvl kgvl.flow_b
scoreboard players add #kgvl kgvl.flow_11 5
execute if score #kgvl kgvl.flow_10 > #kgvl kgvl.flow_11 run return 0
execute if score #kgvl kgvl.flow_Z matches 1 if function flow_main:u run return 0
scoreboard players add #kgvl kgvl.flow_Y 1
scoreboard players add #kgvl kgvl.flow_10 1
function flow_main:s
