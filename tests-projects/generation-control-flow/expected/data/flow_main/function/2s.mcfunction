execute unless score #kgvl kgvl.flow_2e < #kgvl kgvl.flow_J run return 0
execute if function flow_main:2t run return 1
scoreboard players add #kgvl kgvl.flow_2e 1
return run function flow_main:2s
