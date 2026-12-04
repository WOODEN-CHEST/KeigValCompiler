execute if data storage fibonacci:main {Stopped:"829e25cdca5315f8"} run tellraw @s ["","fibonacci: stopped by ",{storage:"fibonacci:main",nbt:"StoppedBy",interpret:true},", build ","829e25cdca5315f8"]
execute if data storage fibonacci:main {Stopped:"829e25cdca5315f8"} run return 2
tellraw @s ["","fibonacci: ended, build ","829e25cdca5315f8"]
return 0
