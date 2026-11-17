#pragma once
#include "dxgiformat.h"

typedef long HRESULT;
typedef unsigned long ULONG;

struct IUnknown {
    virtual ULONG AddRef() = 0;
    virtual ULONG Release() = 0;
};
struct ID3D12Object : IUnknown {};
struct ID3D12Device : ID3D12Object {};
struct ID3D12CommandQueue : ID3D12Object {};
struct ID3D12Resource : ID3D12Object {};
struct ID3D12Fence : ID3D12Object {};

enum D3D12_RESOURCE_STATES { D3D12_RESOURCE_STATE_COMMON = 0 };
enum D3D12_HEAP_TYPE { D3D12_HEAP_TYPE_DEFAULT = 1 };
struct D3D12_RESOURCE_DESC;
struct D3D12_CLEAR_VALUE;
