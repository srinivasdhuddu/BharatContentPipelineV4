# Bharat Cinema OS - Phase D5.5 - native stk_bridge build.
#
# Produces:   stk_bridge.{dll,so,dylib}
# C ABI:      stk_bridge_plucked_synth, stk_bridge_banded_synth
# Headers:    include/stk_bridge.h
#
# Core library has ZERO external dependencies (C++17 + libstdc++ only).
# JUCE realtime monitor is OPTIONAL behind BCP_STK_BRIDGE_WITH_JUCE.

cmake_minimum_required(VERSION 3.20)
project(stk_bridge LANGUAGES CXX VERSION 1.0.0)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
set(CMAKE_VISIBILITY_INLINES_HIDDEN ON)
set(CMAKE_C_VISIBILITY_PRESET hidden)
set(CMAKE_CXX_VISIBILITY_PRESET hidden)

option(BCP_STK_BRIDGE_WITH_JUCE
       "Compile the optional JUCE realtime monitor shim (engineers only)"
       OFF)

set(STK_BRIDGE_SOURCES src/stk_bridge.cpp)

if (BCP_STK_BRIDGE_WITH_JUCE)
    message(STATUS "stk_bridge: JUCE realtime monitor ENABLED")
    list(APPEND STK_BRIDGE_SOURCES src/juce_host.cpp)
endif()

add_library(stk_bridge SHARED ${STK_BRIDGE_SOURCES})

target_include_directories(stk_bridge
    PUBLIC  $<BUILD_INTERFACE:${CMAKE_CURRENT_SOURCE_DIR}/include>
            $<INSTALL_INTERFACE:include>)

if (BCP_STK_BRIDGE_WITH_JUCE)
    target_compile_definitions(stk_bridge PRIVATE BCP_STK_BRIDGE_WITH_JUCE=1)
    # Expect JUCE made available via find_package or add_subdirectory by
    # the operator (we deliberately do not vendor JUCE here).
    find_package(juce CONFIG REQUIRED)
    target_link_libraries(stk_bridge PRIVATE
        juce::juce_audio_devices
        juce::juce_audio_basics
        juce::juce_core)
endif()

if (MSVC)
    target_compile_options(stk_bridge PRIVATE /W4 /permissive-)
else()
    target_compile_options(stk_bridge PRIVATE
        -Wall -Wextra -Wpedantic -fvisibility=hidden)
endif()

# ─── install layout ────────────────────────────────────────────
include(GNUInstallDirs)
install(TARGETS stk_bridge
        RUNTIME DESTINATION ${CMAKE_INSTALL_BINDIR}
        LIBRARY DESTINATION ${CMAKE_INSTALL_LIBDIR}
        ARCHIVE DESTINATION ${CMAKE_INSTALL_LIBDIR})
install(DIRECTORY include/ DESTINATION ${CMAKE_INSTALL_INCLUDEDIR})
