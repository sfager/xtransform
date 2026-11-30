<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:value-of select="document('other.xml')/other/@v"/>|<xsl:value-of select="count(document('other.xml')//item)"/>|<xsl:value-of select="document('')/xsl:stylesheet/@version"/>|<xsl:for-each select="document('other.xml')//item"><xsl:value-of select="."/>,</xsl:for-each>|<xsl:value-of select="count(document(''))"/>|<xsl:value-of select="count(document('other.xml') | document('other.xml'))"/></xsl:template>
</xsl:stylesheet>
