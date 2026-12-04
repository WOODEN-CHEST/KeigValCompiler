execute if data storage fibonacci:main {Stopped:"963110a297b54bf8"} run tellraw @s ["","fibonacci: stopped by ",{storage:"fibonacci:main",nbt:"StoppedBy",interpret:true},", build ","963110a297b54bf8"]
execute if data storage fibonacci:main {Stopped:"963110a297b54bf8"} run return 2
tellraw @s ["","fibonacci: ended, build ","963110a297b54bf8"]
return 0
