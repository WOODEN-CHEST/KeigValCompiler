execute unless score #kgvl kgvl.flow_18 matches ..19 run return 0
execute store success score #kgvl kgvl.flow_17 unless score #kgvl kgvl.flow_17 matches 1
execute if score #kgvl kgvl.flow_18 = #kgvl kgvl.flow_c run return run function flow_main:t
scoreboard players operation #kgvl kgvl.flow_19 = #kgvl kgvl.flow_c
scoreboard players add #kgvl kgvl.flow_19 5
execute if score #kgvl kgvl.flow_18 > #kgvl kgvl.flow_19 run return 0
execute if score #kgvl kgvl.flow_17 matches 1 if function flow_main:u run return 0
scoreboard players add #kgvl kgvl.flow_16 1
scoreboard players add #kgvl kgvl.flow_18 1
function flow_main:s
