execute if data storage messages:main {Stopped:"5d5d43c11ccfe362"} run tellraw @s ["","messages: stopped by ",{storage:"messages:main",nbt:"StoppedBy",interpret:true},", build ","5d5d43c11ccfe362"]
execute if data storage messages:main {Stopped:"5d5d43c11ccfe362"} run return 2
tellraw @s ["","messages: ended, build ","5d5d43c11ccfe362"]
return 0
