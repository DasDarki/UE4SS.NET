#include "Containers.hpp"

#include <stdexcept>

#include <Unreal/CoreUObject/UObject/Class.hpp>
#include <Unreal/CoreUObject/UObject/UnrealType.hpp>

#include "Guard.hpp"

using namespace RC;
using namespace RC::Unreal;

namespace UE4SSDotNet
{
    namespace
    {
        class HashContainer
        {
          public:
            HashContainer(void* property, void* address)
            {
                auto* source = static_cast<FProperty*>(property);
                if (auto* map = CastField<FMapProperty>(source))
                {
                    m_key = map->GetKeyProp();
                    m_value = map->GetValueProp();
                    m_map = static_cast<FScriptMap*>(address);
                    m_map_layout = FScriptMap::GetScriptLayout(
                            m_key->GetSize(), m_key->GetMinAlignment(), m_value->GetSize(), m_value->GetMinAlignment());
                }
                else if (auto* set = CastField<FSetProperty>(source))
                {
                    m_key = set->GetElementProp();
                    m_set = static_cast<FScriptSet*>(address);
                    m_set_layout = FScriptSet::GetScriptLayout(m_key->GetSize(), m_key->GetMinAlignment());
                }
                else
                {
                    throw std::invalid_argument{"The property is not a set or map"};
                }
            }

            int32_t count() const
            {
                return m_map ? m_map->Num() : m_set->Num();
            }

            int32_t capacity() const
            {
                return m_map ? m_map->GetMaxIndex() : m_set->GetMaxIndex();
            }

            bool contains_index(int32_t index) const
            {
                return index >= 0 && index < capacity() && (m_map ? m_map->IsValidIndex(index) : m_set->IsValidIndex(index));
            }

            void* element(int32_t index) const
            {
                if (!contains_index(index))
                {
                    return nullptr;
                }
                return m_map ? m_map->GetData(index, m_map_layout) : m_set->GetData(index, m_set_layout);
            }

            void* value(int32_t index) const
            {
                auto* pair = m_map ? static_cast<uint8*>(element(index)) : nullptr;
                return pair ? pair + m_map_layout.ValueOffset : nullptr;
            }

            int32_t find(const void* key) const
            {
                const auto hash = [this](const void* element) { return m_key->GetValueTypeHash(element); };
                const auto equals = [this](const void* left, const void* right) { return m_key->Identical(left, right); };
                return m_map ? m_map->FindPairIndex(key, m_map_layout, hash, equals) : m_set->FindIndex(key, m_set_layout, hash, equals);
            }

            void add(const void* key, const void* new_value) const
            {
                if (const auto index = find(key); index != INDEX_NONE)
                {
                    if (m_map)
                    {
                        m_value->CopyCompleteValue(value(index), new_value);
                    }
                    return;
                }
                const auto hash = [this](const void* element) { return m_key->GetValueTypeHash(element); };
                const auto equals = [this](const void* left, const void* right) { return m_key->Identical(left, right); };
                if (m_map)
                {
                    m_map->FindOrAdd(key, m_map_layout, hash, equals, [&](void* key_address, void* value_address) {
                        construct(m_key, key_address, key);
                        construct(m_value, value_address, new_value);
                    });
                    return;
                }
                m_set->FindOrAdd(key, m_set_layout, hash, equals, [&](void* address) {
                    construct(m_key, address, key);
                });
            }

            bool remove(int32_t index) const
            {
                auto* address = element(index);
                if (!address)
                {
                    return false;
                }
                if (m_map)
                {
                    m_value->DestroyValue(value(index));
                    m_key->DestroyValue(address);
                    m_map->RemoveAt(index, m_map_layout);
                }
                else
                {
                    m_key->DestroyValue(address);
                    m_set->RemoveAt(index, m_set_layout);
                }
                return true;
            }

            void clear() const
            {
                for (auto index = capacity() - 1; index >= 0; --index)
                {
                    if (auto* address = element(index))
                    {
                        if (m_map)
                        {
                            m_value->DestroyValue(value(index));
                        }
                        m_key->DestroyValue(address);
                    }
                }
                if (m_map)
                {
                    m_map->Empty(0, m_map_layout);
                }
                else
                {
                    m_set->Empty(0, m_set_layout);
                }
            }

          private:
            static void construct(FProperty* property, void* destination, const void* source)
            {
                property->InitializeValue(destination);
                property->CopyCompleteValue(destination, source);
            }

            FProperty* m_key{};
            FProperty* m_value{};
            FScriptMap* m_map{};
            FScriptSet* m_set{};
            FScriptMapLayout m_map_layout{};
            FScriptSetLayout m_set_layout{};
        };

        FScriptArrayHelper get_array(void* property, void* address)
        {
            auto* array = CastField<FArrayProperty>(static_cast<FProperty*>(property));
            if (!array)
            {
                throw std::invalid_argument{"The property is not an array"};
            }
            return {array, address};
        }

        void require_range(bool valid)
        {
            if (!valid)
            {
                throw std::out_of_range{"The array range is invalid"};
            }
        }
    }

    int32_t array_resize(void* property, void* address, int32_t count)
    {
        return guarded_void(STR("Resizing an array"), [&] {
            require_range(count >= 0);
            get_array(property, address).Resize(count);
        });
    }

    int32_t array_insert(void* property, void* address, int32_t index, int32_t count)
    {
        return guarded_void(STR("Inserting into an array"), [&] {
            auto array = get_array(property, address);
            require_range(count >= 0 && index >= 0 && index <= array.Num());
            array.InsertValues(index, count);
        });
    }

    int32_t array_remove(void* property, void* address, int32_t index, int32_t count)
    {
        return guarded_void(STR("Removing from an array"), [&] {
            auto array = get_array(property, address);
            require_range(count >= 0 && index >= 0 && index <= array.Num() - count);
            array.RemoveValues(index, count);
        });
    }

    int32_t container_count(void* property, void* address)
    {
        return guarded<int32_t>(STR("Reading a container"), -1, [&] { return HashContainer{property, address}.count(); });
    }

    int32_t container_capacity(void* property, void* address)
    {
        return guarded<int32_t>(STR("Reading a container"), -1, [&] { return HashContainer{property, address}.capacity(); });
    }

    void* container_element(void* property, void* address, int32_t index)
    {
        return guarded<void*>(STR("Reading a container element"), nullptr, [&] { return HashContainer{property, address}.element(index); });
    }

    void* container_value(void* property, void* address, int32_t index)
    {
        return guarded<void*>(STR("Reading a map value"), nullptr, [&] { return HashContainer{property, address}.value(index); });
    }

    int32_t container_find(void* property, void* address, const void* key)
    {
        return guarded<int32_t>(STR("Searching a container"), -1, [&] { return HashContainer{property, address}.find(key); });
    }

    int32_t container_add(void* property, void* address, const void* key, const void* value)
    {
        return guarded_void(STR("Adding to a container"), [&] { HashContainer{property, address}.add(key, value); });
    }

    int32_t container_remove(void* property, void* address, int32_t index)
    {
        return guarded<int32_t>(STR("Removing from a container"), 0, [&] { return HashContainer{property, address}.remove(index) ? 1 : 0; });
    }

    int32_t container_clear(void* property, void* address)
    {
        return guarded_void(STR("Clearing a container"), [&] { HashContainer{property, address}.clear(); });
    }
}
