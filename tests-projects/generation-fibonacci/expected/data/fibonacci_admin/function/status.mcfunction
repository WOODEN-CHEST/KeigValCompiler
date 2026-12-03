execute if data storage fibonacci:main {Stopped:"b92d174970e5c5c9"} run tellraw @s ["","fibonacci: stopped by ",{storage:"fibonacci:main",nbt:"StoppedBy",interpret:true},", build ","b92d174970e5c5c9"]
execute if data storage fibonacci:main {Stopped:"b92d174970e5c5c9"} run return 2
tellraw @s ["","fibonacci: ended, build ","b92d174970e5c5c9"]
return 0
