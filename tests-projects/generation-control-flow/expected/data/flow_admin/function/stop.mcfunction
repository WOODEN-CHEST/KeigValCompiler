function flow_main:2o
data modify storage flow:main Stopped set value "fa26172aaae81946"
data modify storage flow:main StoppedBy set value "stop"
say flow: stopped. It stays stopped until "function flow_admin:resume" runs.
