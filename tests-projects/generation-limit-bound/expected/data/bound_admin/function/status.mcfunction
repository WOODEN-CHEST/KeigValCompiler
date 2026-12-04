execute if data storage bound:main {Stopped:"73595bea18bb31fe"} run tellraw @s ["","bound: stopped by ",{storage:"bound:main",nbt:"StoppedBy",interpret:true},", build ","73595bea18bb31fe"]
execute if data storage bound:main {Stopped:"73595bea18bb31fe"} run return 2
tellraw @s ["","bound: ended, build ","73595bea18bb31fe"]
return 0
