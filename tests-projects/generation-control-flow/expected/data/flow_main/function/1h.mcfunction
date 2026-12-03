execute if score #kgvl kgvl.flow_1h matches 1 run return run function flow_main:1i
scoreboard players set #kgvl kgvl.flow_1m 0
scoreboard players operation #kgvl kgvl.flow_1m -= #kgvl kgvl.flow_1g
execute store result score #kgvl kgvl.flow_1l run function flow_main:1k
