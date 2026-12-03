execute if data storage endless:main {Stopped:"ff8c8a05205b657d"} run tellraw @s ["","endless: stopped by ",{storage:"endless:main",nbt:"StoppedBy",interpret:true},", build ","ff8c8a05205b657d"]
execute if data storage endless:main {Stopped:"ff8c8a05205b657d"} run return 2
tellraw @s ["","endless: ended, build ","ff8c8a05205b657d"]
return 0
