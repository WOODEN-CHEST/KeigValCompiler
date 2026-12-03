scoreboard players operation #kgvl kgvl.flow_1g = #kgvl kgvl.flow_k
execute if score #kgvl kgvl.flow_j > #kgvl kgvl.flow_k run scoreboard players operation #kgvl kgvl.flow_1g = #kgvl kgvl.flow_j
execute store success score #kgvl kgvl.flow_1h if score #kgvl kgvl.flow_k matches ..-1
execute if score #kgvl kgvl.flow_j matches 0 store success score #kgvl kgvl.flow_1h if score #kgvl kgvl.flow_k matches 1..
function flow_main:1g
function flow_main:1h
function flow_main:1j
scoreboard players operation #kgvl kgvl.flow_1i *= #kgvl kgvl.flow_T
scoreboard players operation #kgvl kgvl.flow_1j = #kgvl kgvl.flow_1k
scoreboard players operation #kgvl kgvl.flow_1j *= #kgvl kgvl.flow_E
scoreboard players operation #kgvl kgvl.flow_1i += #kgvl kgvl.flow_1j
return run scoreboard players operation #kgvl kgvl.flow_1i += #kgvl kgvl.flow_1l
