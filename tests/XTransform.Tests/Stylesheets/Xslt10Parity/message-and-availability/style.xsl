<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:message>progress message</xsl:message>done|<xsl:value-of select="element-available('xsl:for-each')"/>|<xsl:value-of select="element-available('xsl:nothing')"/>|<xsl:value-of select="function-available('string-length')"/>|<xsl:value-of select="function-available('nothing')"/>|<xsl:value-of select="system-property('xsl:vendor') != ''"/></xsl:template>
</xsl:stylesheet>
